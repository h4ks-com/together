"""Generates the build-mode catalogue with Hunyuan3D 2.1, on the GPU, one item after another, for as long as it takes.

For each item in items.json:  picture (HunyuanDiT, from the prompt)  ->  background removed  ->  3D shape  ->
faces reduced  ->  painted texture (PBR)  ->  textured .glb.  Then Blender (in the background, while the GPU carries on)
decimates it to the item's face budget, scales it to its real size, puts its origin at the bottom centre, saves the
final .glb and a thumbnail for the catalogue panel.

Finished items are skipped, so it can be stopped and started again at any time; a failed item is logged and the run
moves on. Progress: catalogue/status.json and catalogue/generate.log.

Run with Hunyuan's own Python, from Hunyuan's folder (run_catalogue.bat does this):
    C:\\AI\\Hunyuan3D-2.1\\venv\\Scripts\\python.exe generate_catalogue.py [--only id1,id2] [--seed 1234]
"""
import argparse
import json
import os
import subprocess
import sys
import time
import traceback

HERE = os.path.dirname(os.path.abspath(__file__))
HUNYUAN = r"C:\AI\Hunyuan3D-2.1"
BLENDER = r"C:\Program Files\Blender Foundation\Blender 5.1\blender.exe"
OUT = os.path.normpath(os.path.join(HERE, "..", "catalogue"))
RAW = os.path.join(OUT, "raw")
FINAL = os.path.join(OUT, "final")
LOG = os.path.join(OUT, "generate.log")
STATUS = os.path.join(OUT, "status.json")

os.makedirs(RAW, exist_ok=True)
os.makedirs(FINAL, exist_ok=True)
os.chdir(HUNYUAN)
sys.path.insert(0, HUNYUAN)
sys.path.insert(0, os.path.join(HUNYUAN, "hy3dshape"))
sys.path.insert(0, os.path.join(HUNYUAN, "hy3dpaint"))


def log(msg):
    line = time.strftime("%Y-%m-%d %H:%M:%S ") + msg
    print(line, flush=True)
    with open(LOG, "a", encoding="utf-8") as f:
        f.write(line + "\n")


def load_status():
    try:
        with open(STATUS, encoding="utf-8") as f:
            return json.load(f)
    except Exception:
        return {}


def save_status(s):
    tmp = STATUS + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(s, f, indent=1)
    os.replace(tmp, STATUS)


def set_status(iid, entry):
    """Blender writes to the same file when it finishes an item, so always merge into what is there now."""
    for _ in range(20):
        try:
            s = load_status()
            s[iid] = entry
            save_status(s)
            return
        except Exception:
            time.sleep(0.5)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", default="", help="comma-separated item ids")
    ap.add_argument("--seed", type=int, default=1234)
    ap.add_argument("--steps", type=int, default=30, help="shape diffusion steps")
    ap.add_argument("--octree", type=int, default=256)
    ap.add_argument("--no-texture", action="store_true")
    args = ap.parse_args()

    with open(os.path.join(HERE, "items.json"), encoding="utf-8") as f:
        spec = json.load(f)
    items = spec["items"]
    style = spec.get("style", "")
    if args.only:
        want = set(args.only.split(","))
        items = [i for i in items if i["id"] in want]
    status = load_status()
    todo = [i for i in items if status.get(i["id"], {}).get("state") not in ("done", "posted")]
    log(f"catalogue: {len(items)} items, {len(todo)} still to make")
    if not todo:
        return

    # ---------------------------------------------------------------- the models, on the GPU
    import torch
    if not torch.cuda.is_available():
        log("STOPPING: PyTorch can't see the graphics card (CUDA). This must run on the GPU.")
        sys.exit(2)
    log(f"GPU: {torch.cuda.get_device_name(0)}, {torch.cuda.get_device_properties(0).total_memory / 2**30:.1f} GB")
    try:
        from torchvision_fix import apply_fix
        apply_fix()
    except Exception as e:
        log(f"torchvision fix not applied: {e}")
    from hy3dgen.text2image import HunyuanDiTPipeline
    from hy3dshape import FaceReducer, FloaterRemover, DegenerateFaceRemover, Hunyuan3DDiTFlowMatchingPipeline
    from hy3dshape.pipelines import export_to_trimesh
    from hy3dshape.rembg import BackgroundRemover
    from hy3dpaint.convert_utils import create_glb_with_pbr_materials

    log("loading the picture model (HunyuanDiT)...")
    t2i = HunyuanDiTPipeline("Tencent-Hunyuan/HunyuanDiT-v1.1-Diffusers-Distilled", device="cuda")
    t2i.pipe.enable_model_cpu_offload()      # streams to the GPU for each picture, out of the way otherwise
    rmbg = BackgroundRemover()
    log("loading the shape model...")
    shape = Hunyuan3DDiTFlowMatchingPipeline.from_pretrained("tencent/Hunyuan3D-2.1", subfolder="hunyuan3d-dit-v2-1",
                                                              use_safetensors=False, device="cuda")
    floaters, degenerate, reduce_faces = FloaterRemover(), DegenerateFaceRemover(), FaceReducer()
    paint = None
    if not args.no_texture:
        log("loading the texture model...")
        from hy3dpaint.textureGenPipeline import Hunyuan3DPaintPipeline, Hunyuan3DPaintConfig
        conf = Hunyuan3DPaintConfig(max_num_view=6, resolution=512)      # fits 16 GB
        conf.realesrgan_ckpt_path = "hy3dpaint/ckpt/RealESRGAN_x4plus.pth"
        conf.multiview_cfg_path = "hy3dpaint/cfgs/hunyuan-paint-pbr.yaml"
        conf.custom_pipeline = "hy3dpaint/hunyuanpaintpbr"
        paint = Hunyuan3DPaintPipeline(conf)
        paint.models["multiview_model"].pipeline.to("cpu")
        if hasattr(paint.models["multiview_model"], "dino_v2"):
            paint.models["multiview_model"].dino_v2.to("cpu")
        torch.cuda.empty_cache()
    log("models ready")

    blender_jobs = []
    for n, item in enumerate(todo, 1):
        iid = item["id"]
        folder = os.path.join(RAW, iid)
        os.makedirs(folder, exist_ok=True)
        t0 = time.time()
        log(f"[{n}/{len(todo)}] {iid}: {item['p']}")
        set_status(iid, {"state": "working", "cat": item["cat"], "started": time.time()})
        try:
            # 1. the picture
            pic = os.path.join(folder, "picture.png")
            if os.path.exists(pic):
                from PIL import Image
                image = Image.open(pic)
            else:
                prompt = f"{item['p']}, {style}" if style and len(item['p']) + len(style) + 2 <= 60 else item["p"]
                image = t2i(prompt, seed=args.seed)
                image.save(pic)
            # 2. background off, 3. shape
            image = rmbg(image.convert("RGB"))
            image.save(os.path.join(folder, "cutout.png"))
            gen = torch.Generator().manual_seed(args.seed)
            out = shape(image=image, num_inference_steps=args.steps, guidance_scale=5.0, generator=gen,
                        octree_resolution=args.octree, num_chunks=200000, output_type="mesh")
            mesh = export_to_trimesh(out)[0]
            mesh = floaters(mesh)
            mesh = degenerate(mesh)
            mesh = reduce_faces(mesh, max_facenum=40000)
            white = os.path.join(folder, "white_mesh.obj")
            mesh.export(white)
            result = white
            # 4. paint it (the shape model steps aside for the texture models, as the Hunyuan app does on 16 GB)
            if paint is not None:
                mv = paint.models["multiview_model"]
                torch.cuda.synchronize()
                shape.to("cpu")
                torch.cuda.synchronize()
                mv.pipeline.to("cuda")
                if hasattr(mv, "dino_v2"):
                    mv.dino_v2.to("cuda")
                torch.cuda.synchronize()
                try:
                    textured_obj = os.path.join(folder, "textured_mesh.obj")
                    textured_obj = paint(mesh_path=white, image_path=image, output_mesh_path=textured_obj, save_glb=False)
                finally:
                    mv.pipeline.to("cpu")
                    if hasattr(mv, "dino_v2"):
                        mv.dino_v2.to("cpu")
                    shape.to("cuda")
                    torch.cuda.synchronize()
                    torch.cuda.empty_cache()
                glb = os.path.join(folder, "textured_mesh.glb")
                create_glb_with_pbr_materials(textured_obj, {
                    "albedo": textured_obj.replace(".obj", ".jpg"),
                    "metallic": textured_obj.replace(".obj", "_metallic.jpg"),
                    "roughness": textured_obj.replace(".obj", "_roughness.jpg"),
                }, glb)
                result = glb
            took = time.time() - t0
            set_status(iid, {"state": "done", "cat": item["cat"], "raw": result, "seconds": round(took)})
            log(f"    made in {took / 60:.1f} min -> {result}")
            # 5. Blender tidies it up in the background while the GPU starts the next one
            blender_jobs = [j for j in blender_jobs if j.poll() is None]
            while len(blender_jobs) >= 2:
                time.sleep(2)
                blender_jobs = [j for j in blender_jobs if j.poll() is None]
            post_log = open(os.path.join(folder, "blender.log"), "w", encoding="utf-8")
            blender_jobs.append(subprocess.Popen(
                [BLENDER, "-b", "--factory-startup", "-P", os.path.join(HERE, "post_item.py"), "--",
                 result, os.path.join(FINAL, item["cat"]), iid, str(item["size"]), str(item["faces"]), STATUS],
                stdout=post_log, stderr=subprocess.STDOUT))
        except Exception as e:
            set_status(iid, {"state": "failed", "cat": item["cat"], "error": f"{type(e).__name__}: {e}"})
            log(f"    FAILED: {type(e).__name__}: {e}")
            with open(LOG, "a", encoding="utf-8") as f:
                traceback.print_exc(file=f)
            try:
                torch.cuda.empty_cache()
            except Exception:
                pass
    for j in blender_jobs:
        j.wait()
    done = sum(1 for v in load_status().values() if v.get("state") == "posted")
    log(f"finished this run. {done} items are ready in {FINAL}")


if __name__ == "__main__":
    main()
