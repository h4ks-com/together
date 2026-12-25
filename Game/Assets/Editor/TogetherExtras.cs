// Together: sky, the playable first-person player, and the Windows build that is refreshed on every batch run.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static partial class TogetherExtras
{
    public const string BuildDir = "../Build";

    /// <summary>Gives each material its painted surface pattern (floorboards, tiles, weave, wallpaper, wood grain).</summary>
    public static void ApplyPattern(Material m, string name)
    {
        float pattern = 0, scale = 0.14f, strength = 1f, paintScale = 3f;
        if (name == "floor_honey" || name == "floor_redwood" || name == "floor_attic" || name == "wood_deck") { pattern = 1; scale = 0.14f; }
        else if (name == "floor_basement") { pattern = 2; scale = 0.6f; strength = 0.6f; }
        else if (name == "roof_tiles") { pattern = 2; scale = 0.28f; strength = 1.2f; }
        else if (name == "ground_paving") { pattern = 2; scale = 0.5f; strength = 0.8f; }
        else if (name == "floor_carpet") { pattern = 3; scale = 1f; strength = 0.7f; paintScale = 5f; }
        else if (name == "ceiling_attic") { pattern = 1; scale = 0.16f; strength = 0.7f; }
        else if (name == "wood_stair") { pattern = 5; strength = 1f; }
        else if (name == "floor_kitchen") { pattern = 2; scale = 0.45f; strength = 0.9f; }
        else if (name == "floor_bath") { pattern = 2; scale = 0.4f; strength = 1.1f; m.SetFloat("_Checker", 0.16f); }
        else if (name == "wall_bath") { pattern = 2; scale = 0.2f; strength = 1.0f; }
        else if (name == "tile_splash") { pattern = 2; scale = 0.1f; strength = 1.2f; }
        else if (name == "wall_blush") { pattern = 4; scale = 0.16f; strength = 1.0f; }
        else if (name == "wall_hall") { pattern = 4; scale = 0.22f; strength = 0.7f; }
        else if (name.StartsWith("fabric_")) { pattern = 3; scale = 1f; strength = 1f; paintScale = 5f; }
        else if (name.StartsWith("wood_") || name.StartsWith("trim_wood") || name.StartsWith("door_")) { pattern = 5; strength = 1f; }
        if (name.StartsWith("wall_") || name.StartsWith("ceiling")) { paintScale = 1.6f; m.SetFloat("_Paint", 0.035f); }
        bool soft = name == "fabric_oatmeal" || name == "fabric_olive" || name == "fabric_duvet_bed" || name == "fabric_linen_white" || name == "fabric_beanbag" || name == "fabric_blush";
        m.SetFloat("_Soft", soft ? 1f : 0f);
        m.SetFloat("_Pattern", pattern);
        m.SetFloat("_PatternScale", scale);
        m.SetFloat("_PatternStrength", strength);
        m.SetFloat("_PaintScale", paintScale);
    }

    public static void BuildSky()
    {
        const string path = "Assets/Art/Materials/_Sky.mat";
        var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (sky == null)
        {
            sky = new Material(Shader.Find("Together/Sky"));
            AssetDatabase.CreateAsset(sky, path);
        }
        sky.shader = Shader.Find("Together/Sky");
        // the sun sits out over the balcony (north in the plan = -z here), matching the baked sunlight
        var toSun = -TogetherBuild.B(0.35f, -0.75f, -0.5f).normalized;
        sky.SetVector("_SunDir", toSun);
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;   // the sky is a backdrop, not a light
    }

    public static void BuildPlayer()
    {
        var player = new GameObject("Player");
        var (spawnAt, spawnFacing) = HouseData.Spawn();                            // just inside the front door
        player.transform.position = spawnAt;
        player.transform.rotation = spawnFacing;
        var cc = player.AddComponent<CharacterController>();
        cc.height = 1.6f;
        cc.radius = 0.22f;
        cc.center = new Vector3(0, 0.8f, 0);
        cc.stepOffset = 0.25f;
        cc.skinWidth = 0.03f;

        var head = new GameObject("Head");
        head.transform.SetParent(player.transform, false);
        head.transform.localPosition = new Vector3(0, 1.5f, 0);
        var cam = head.AddComponent<Camera>();
        cam.fieldOfView = 62;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 200;
        cam.allowHDR = true;
        cam.clearFlags = CameraClearFlags.Skybox;
        head.tag = "MainCamera";
        head.AddComponent<AudioListener>();
        var extra = head.AddComponent<UniversalAdditionalCameraData>();
        extra.renderPostProcessing = true;
        extra.stopNaN = true;
        extra.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        extra.antialiasingQuality = AntialiasingQuality.High;

        new GameObject("SoftSeats").AddComponent<Together.World.SoftSeats>();
        var fp = player.AddComponent<Together.Player.FirstPersonController>();
        fp.head = head.transform;
    }

    /// <summary>The phone's and TV's browser is a program of its own, copied in beside the game by its package. That copy
    /// has come out with files missing (its language data, its resources), and then the browser dies as it starts and
    /// every screen stays dead. After each build: whatever is missing or the wrong size is put in from the package, and
    /// the build fails if the browser still isn't whole.</summary>
    static void BrowserWhole(string dir)
    {
        var cache = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "PackageCache"));
        var src = Directory.GetDirectories(cache, "dev.voltstro.unitywebbrowser.engine.cef.win.x64*").Select(d => Path.Combine(d, "Engine~")).FirstOrDefault(Directory.Exists);
        if (src == null) throw new System.Exception("the browser's package isn't in Library/PackageCache");
        var to = Path.Combine(dir, "Together_Data", "UWB");
        int put = 0;
        foreach (var file in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
        {
            var dest = Path.Combine(to, file.Substring(src.Length + 1));
            if (File.Exists(dest) && new FileInfo(dest).Length == new FileInfo(file).Length) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            File.Copy(file, dest, true);
            put++;
        }
        foreach (var need in new[] { "icudtl.dat", "resources.pak", "libcef.dll", "UnityWebBrowser.Engine.Cef.exe", "locales/en-US.pak" })
            if (!File.Exists(Path.Combine(to, need))) throw new System.Exception("the browser beside the game is missing " + need);
        Debug.Log(put > 0 ? $"[Together] the browser beside the game was missing {put} file(s): put in" : "[Together] the browser beside the game is whole");
    }

    /// <summary>Which release this build is and when it was made, for the game's own updater (Scripts/UI/Updater.cs),
    /// written into Resources (not kept in git) just before the game is built. The tag comes from GitHub's build of a
    /// version tag (v...); a build made anywhere else has none, and is told apart by when it was made.</summary>
    public static void Stamp()
    {
        string tag = "";
        string full = System.Environment.GetEnvironmentVariable("GITHUB_REF") ?? "";
        if (full.StartsWith("refs/tags/")) tag = full.Substring("refs/tags/".Length);
        if (tag == "" && System.Environment.GetEnvironmentVariable("GITHUB_REF_TYPE") == "tag") tag = System.Environment.GetEnvironmentVariable("GITHUB_REF_NAME") ?? "";
        var file = Path.Combine(Application.dataPath, "..", "build_tag.txt");      // (written by the workflow, in case the build's container is told nothing)
        if (tag == "" && File.Exists(file)) tag = File.ReadAllText(file).Trim();
        if (!tag.StartsWith("v")) tag = "";
        Directory.CreateDirectory(Path.Combine(Application.dataPath, "Resources"));
        string when = System.DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture);
        File.WriteAllText(Path.Combine(Application.dataPath, "Resources", "build_stamp.txt"), "tag=" + tag + "\nbuilt=" + when + "\n");
        AssetDatabase.ImportAsset("Assets/Resources/build_stamp.txt", ImportAssetOptions.ForceUpdate);
        Debug.Log("[Together] build stamp: " + (tag == "" ? "no release tag (a build made here)" : tag) + ", " + when);
    }

    [MenuItem("Together/5. Build the game (Windows)")]
    public static void BuildGame()
    {
        TogetherTown.Ensure();      // (the town's surfaces and rooms)
        // TG_BUILD_DIR builds somewhere else (a test copy), leaving the main build alone
        var dir = Path.GetFullPath(System.Environment.GetEnvironmentVariable("TG_BUILD_DIR") ?? Path.Combine(Application.dataPath, "..", BuildDir));
        Directory.CreateDirectory(dir);
        PlayerSettings.productName = "Together";
        PlayerSettings.companyName = "Together";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        Stamp(); var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Apartment.unity" },
            locationPathName = Path.Combine(dir, "Together.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = System.Environment.GetEnvironmentVariable("TG_DEV") == "1" ? BuildOptions.Development : BuildOptions.None,
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new System.Exception("Player build failed: " + report.summary.result + ", errors: " + report.summary.totalErrors);
        // speech recognition ships next to the game, for players who turn captions on
        var a11ySrc = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Accessibility_src"));
        if (Directory.Exists(a11ySrc))
            foreach (var file in Directory.GetFiles(a11ySrc, "*", SearchOption.AllDirectories))
            {
                var to = Path.Combine(dir, "Accessibility", file.Substring(a11ySrc.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                if (!File.Exists(to) || new FileInfo(to).Length != new FileInfo(file).Length) File.Copy(file, to, true);
            }
        // helper programs (ffmpeg for the TV and radios) ship in Tools
        var toolsSrc = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Tools_src"));
        if (Directory.Exists(toolsSrc))
            foreach (var file in Directory.GetFiles(toolsSrc, "*", SearchOption.AllDirectories))
            {
                var to = Path.Combine(dir, "Tools", file.Substring(toolsSrc.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                if (!File.Exists(to) || new FileInfo(to).Length != new FileInfo(file).Length) File.Copy(file, to, true);
            }
        CopyWeb(dir);
        BrowserWhole(dir);
        Debug.Log($"[Together] game built: {Path.Combine(dir, "Together.exe")} ({report.summary.totalSize / (1024 * 1024)} MB)");
    }

    /// <summary>The phone's own screens and the in-game websites (Web_src: PhoneOS, Sites) ship in Web, always fresh.</summary>
    public static void CopyWeb(string dir)
    {
        var webSrc = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Web_src"));
        if (!Directory.Exists(webSrc)) return;
        var webTo = Path.Combine(dir, "Web");
        foreach (var file in Directory.GetFiles(webSrc, "*", SearchOption.AllDirectories))
        {
            var to = Path.Combine(webTo, file.Substring(webSrc.Length + 1));
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            if (!File.Exists(to) || File.GetLastWriteTimeUtc(to) < File.GetLastWriteTimeUtc(file) || new FileInfo(to).Length != new FileInfo(file).Length)
                File.Copy(file, to, true);
        }
    }

    public const string LinuxBuildDir = "../Build_Linux/Together";

    /// <summary>The Linux version (x64: Mint, Ubuntu and the like), in Build_Linux/Together, whole: the browser, ffmpeg, Node
    /// and Whisper beside it (tools/fetch_linux.sh gets those), and a script that starts it.</summary>
    [MenuItem("Together/7. Build the game (Linux)")]
    public static void BuildLinux()
    {
        try
        { TogetherTown.Ensure();
            var root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..")); var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", LinuxBuildDir)); Directory.CreateDirectory(dir);
            foreach (var need in new[] { "ffmpeg/ffmpeg", "node/node", "whisper/whisper-server" }) if (!File.Exists(Path.Combine(root, "Tools_linux", need))) throw new System.Exception("run tools/fetch_linux.sh first: no " + need);
            PlayerSettings.productName = "Together"; PlayerSettings.companyName = "Together"; PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900; PlayerSettings.resizableWindow = true;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            Stamp(); var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/Scenes/Apartment.unity" }, locationPathName = Path.Combine(dir, "Together.x86_64"), target = BuildTarget.StandaloneLinux64, options = BuildOptions.None });
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Linux build failed: " + report.summary.result + ", errors: " + report.summary.totalErrors);
            int CopyAll(string src, string to)
            {
                int n = 0; foreach (var file in Directory.GetFiles(src, "*", SearchOption.AllDirectories)) { var t = Path.Combine(to, file.Substring(src.Length + 1)); Directory.CreateDirectory(Path.GetDirectoryName(t)); if (File.Exists(t) && new FileInfo(t).Length == new FileInfo(file).Length) continue; File.Copy(file, t, true); n++; }
                return n;
            }
            var engine = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/dev.voltstro.unitywebbrowser.engine.cef.linux.x64"); if (engine == null) throw new System.Exception("the browser's Linux package isn't installed");
            var uwb = Path.Combine(dir, "Together_Data", "UWB"); int put = CopyAll(Path.Combine(engine.resolvedPath, "Engine~"), uwb);
            foreach (var need in new[] { "icudtl.dat", "resources.pak", "libcef.so", "UnityWebBrowser.Engine.Cef", "locales/en-US.pak" }) if (!File.Exists(Path.Combine(uwb, need))) throw new System.Exception("the browser beside the game is missing " + need);
            CopyAll(Path.Combine(root, "Tools_linux", "ffmpeg"), Path.Combine(dir, "Tools", "ffmpeg")); CopyAll(Path.Combine(root, "Tools_linux", "node"), Path.Combine(dir, "Tools", "node"));
            foreach (var d in new[] { "ytcast", "blender_addon" }) if (Directory.Exists(Path.Combine(root, "Tools_src", d))) CopyAll(Path.Combine(root, "Tools_src", d), Path.Combine(dir, "Tools", d));
            CopyAll(Path.Combine(root, "Tools_linux", "whisper"), Path.Combine(dir, "Accessibility", "whisper")); var model = Path.Combine(root, "Accessibility_src", "whisper", "ggml-base.bin"); if (File.Exists(model)) File.Copy(model, Path.Combine(dir, "Accessibility", "whisper", "ggml-base.bin"), true);
            CopyWeb(dir); Directory.CreateDirectory(Path.Combine(dir, "Avatars")); if (File.Exists(Path.Combine(root, "THIRD_PARTY.md"))) File.Copy(Path.Combine(root, "THIRD_PARTY.md"), Path.Combine(dir, "THIRD_PARTY.md"), true);
            File.WriteAllText(Path.Combine(dir, "play.sh"), "#!/bin/sh\n# Starts Together.\ncd \"$(dirname \"$(readlink -f \"$0\")\")\" || exit 1\nchmod u+x Together.x86_64 Together_Data/UWB/UnityWebBrowser.Engine.Cef Tools/ffmpeg/ffmpeg Tools/node/node Accessibility/whisper/whisper-server 2>/dev/null\nexec ./Together.x86_64 \"$@\"\n");
            File.WriteAllText(Path.Combine(dir, "READ ME FIRST.txt"),
                "Together for Linux (64-bit: Mint, Ubuntu, Debian, Fedora and the like)\n\n" +
                "1. Unpack the whole folder somewhere in your home folder.\n" +
                "2. Open that folder, then double-click play.sh and choose Run. Or in a terminal there:  ./play.sh\n" +
                "3. Put your .vrm avatars in the Avatars folder.\n\n" +
                "Everything it needs is in the folder: captions, the TV, the radios, casting. Choosing a file (your avatar, a\n" +
                "photo) uses zenity, which Mint has already; if no window opens:  sudo apt install zenity\n\n" +
                "Your graphics card needs its usual driver. On Mint with an NVIDIA card: Driver Manager, the recommended one.\n" +
                "If the picture stays black or the game closes straight away, start it the older way, in a terminal:\n      ./play.sh -force-glcore\n\n" +
                "If something doesn't work, please send this file:\n      ~/.config/unity3d/Together/Together/Player.log\n");
            Debug.Log($"[Together] Linux game built: {dir} ({report.summary.totalSize / (1024 * 1024)} MB; {put} browser files put in)");
        }
        catch (System.Exception e) { Debug.LogError("[Together] Linux build FAILED: " + e); EditorApplication.Exit(1); }
    }

    public const string MacBuildDir = "../Build_Mac";

    /// <summary>The Mac version: one Together.app that runs on both Intel and Apple-silicon Macs, in Build_Mac, with an
    /// Avatars folder and the speech-recognition model beside it (the Whisper program itself comes from Homebrew on a Mac).</summary>
    [MenuItem("Together/6. Build the game (Mac)")]
    public static void BuildMac()
    {
        // the built-in browser (YouTube on the TV) ships for one kind of Mac chip at a time, so there are two apps
        BuildMac("ARM64", UnityEditor.Build.OSArchitecture.ARM64, "Mac with Apple chip (M1 and later)");
        BuildMac("x64", UnityEditor.Build.OSArchitecture.x64, "Mac with Intel chip");
    }

    static void BuildMac(string arch, UnityEditor.Build.OSArchitecture osArch, string folder)
    {
        var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", MacBuildDir, folder));
        Directory.CreateDirectory(dir);
        PlayerSettings.productName = "Together";
        PlayerSettings.companyName = "Together";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.macOS.microphoneUsageDescription = "Together uses your microphone for voice chat with the other players.";
        // UnityEditor.OSXStandalone only exists where Mac build support is installed; reached by name so this file still
        // compiles on a Unity that has only Windows support (as on the Windows CI runner)
        var macSettings = System.AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("UnityEditor.OSXStandalone.UserBuildSettings")).FirstOrDefault(t => t != null);
        macSettings?.GetProperty("architecture", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.SetValue(null, osArch);
        EditorUserBuildSettings.SetPlatformSettings("Standalone", "OSXUniversal", "Architecture", arch);
        Stamp(); var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Apartment.unity" },
            locationPathName = Path.Combine(dir, "Together.app"),
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.None,
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new System.Exception("Mac build failed: " + report.summary.result + ", errors: " + report.summary.totalErrors);
        Directory.CreateDirectory(Path.Combine(dir, "Avatars"));
        MacBrowserWhole(Path.Combine(dir, "Together.app"), arch);
        // the YouTube helper is plain JavaScript and runs on a Mac as it is; ffmpeg and Node come from Homebrew there
        var ytSrc = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Tools_src", "ytcast"));
        if (Directory.Exists(ytSrc))
            foreach (var file in Directory.GetFiles(ytSrc, "*", SearchOption.AllDirectories))
            {
                var to = Path.Combine(dir, "Tools", "ytcast", file.Substring(ytSrc.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                if (!File.Exists(to) || new FileInfo(to).Length != new FileInfo(file).Length) File.Copy(file, to, true);
            }
        CopyWeb(dir);      // beside Together.app, where Platform.GameFolder points on a Mac
        var model = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Accessibility_src", "whisper", "ggml-base.bin"));
        var modelTo = Path.Combine(dir, "Accessibility", "whisper", "ggml-base.bin");
        if (File.Exists(model) && !File.Exists(modelTo))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(modelTo));
            File.Copy(model, modelTo);
        }
        File.WriteAllText(Path.Combine(dir, "READ ME FIRST.txt"),
            "Together for Mac\n\n" +
            "1. Open Terminal in this folder and run these two lines once (the app isn't from the App Store, and Macs\n" +
            "   with Apple chips only run signed programs; this signs it for your own Mac):\n" +
            "      xattr -cr Together.app\n" +
            "      codesign --force --deep -s - Together.app\n" +
            "   Then right-click Together.app and choose Open. (Keep Together.app in this folder, beside Avatars, Web\n" +
            "   and Tools: it looks for them next to itself.)\n" +
            "   The first start takes a few seconds longer: the game signs the browser that draws the phone, the\n" +
            "   computers and the TV pages for your Mac.\n" +
            "2. Put your .vrm avatars in the Avatars folder next to the app.\n" +
            "3. For captions (speech to text), install Whisper once:  brew install whisper-cpp\n" +
            "   For the TV, the radios and YouTube casting, install once:  brew install ffmpeg node\n" +
            "4. Allow the microphone when asked, for voice chat.\n" +
            "\n" +
            "If the phone's screen stays black: the game tries other ways of starting its browser by itself (give it\n" +
            "two minutes the first time) and remembers the one that works. If it still stays black, please send this\n" +
            "file, which says exactly what happened (lines starting with [Web]):\n" +
            "      ~/Library/Logs/Together/Together/Player.log\n");
        Debug.Log($"[Together] Mac game built: {Path.Combine(dir, "Together.app")} ({report.summary.totalSize / (1024 * 1024)} MB)");
    }
}

public static partial class TogetherPatterns { }

public static partial class TogetherExtras
{
    /// <summary>The browser inside the Mac app (it draws the phone, the computers and the TV pages) must be all there:
    /// every file of its package, and each of its bundles with its Info.plist under that exact name (the package ships
    /// them as "info.plist", which a Mac disk that tells capitals apart would not find). The build fails if it isn't.</summary>
    static void MacBrowserWhole(string app, string arch)
    {
        var engine = Path.Combine(app, "Contents", "Frameworks", "UnityWebBrowser.Engine.Cef.app");
        var pkgName = "dev.voltstro.unitywebbrowser.engine.cef.macos." + (arch == "ARM64" ? "arm64" : "x64");
        var pkg = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/" + pkgName);
        if (pkg == null) throw new System.Exception("Mac build: the browser's package " + pkgName + " isn't installed");
        var src = Path.Combine(pkg.resolvedPath, "Engine~", "UnityWebBrowser.Engine.Cef.app");
        int put = 0, all = 0;
        foreach (var file in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
        {
            all++;
            var rel = file.Substring(src.Length + 1);
            var to = Path.Combine(engine, rel);
            if (File.Exists(to) && new FileInfo(to).Length == new FileInfo(file).Length) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            File.Copy(file, to, true);
            put++;
        }
        int renamed = 0;
        foreach (var plist in Directory.GetFiles(engine, "info.plist", SearchOption.AllDirectories))
        {
            if (Path.GetFileName(plist) == "Info.plist") continue;      // a disk that doesn't tell capitals apart finds both spellings
            var dirOf = Path.GetDirectoryName(plist);
            var tmp = Path.Combine(dirOf, "Info.plist.tmp");
            File.Move(plist, tmp);
            File.Move(tmp, Path.Combine(dirOf, "Info.plist"));
            renamed++;
        }
        var main = Path.Combine(engine, "Contents", "MacOS", "UnityWebBrowser.Engine.Cef");
        if (!File.Exists(main)) throw new System.Exception("Mac build: the browser's program is missing from " + engine);
        Debug.Log($"[Together] Mac ({arch}): the browser inside the app is whole ({all} files, {put} put in, {renamed} Info.plist names set right)");
    }
}

public static class TogetherWardrobe
{
    /// <summary>Turns the five hung jackets into wearable items and points each at its fitted, skinned version.</summary>
    public static void Build()
    {
        var apartment = GameObject.Find("Apartment");
        if (apartment == null) return;
        var all = apartment.GetComponentsInChildren<Transform>(true);
        // by type, not by name: the bedroom's wardrobe cabinet is also called "Wardrobe"
        foreach (var old in Object.FindObjectsByType<Together.World.Wardrobe>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(old.gameObject);
        var wardrobe = new GameObject("JacketWardrobe").AddComponent<Together.World.Wardrobe>();
        foreach (var t in all)
        {
            var parts = t.name.Split('_');
            if (parts.Length != 2 || parts[0] != "Jacket" || t.GetComponent<MeshRenderer>() == null) continue;
            var jacket = t.GetComponent<Together.World.Jacket>();
            if (jacket == null) jacket = t.gameObject.AddComponent<Together.World.Jacket>();
            jacket.id = t.name;
            foreach (var other in all)      // buttons, zip pull, drawstrings travel with their jacket
                if (other != t && other.name.StartsWith(t.name + "_")) other.SetParent(t, true);
            var box = t.GetComponent<BoxCollider>();
            if (box == null) box = t.gameObject.AddComponent<BoxCollider>();
            var r = t.GetComponent<MeshRenderer>();
            box.center = t.InverseTransformPoint(r.bounds.center);
            box.size = r.bounds.size;

            var path = $"Assets/Art/Jackets/{t.name}_Worn.fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer != null)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.isReadable = true;
                importer.importAnimation = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                string key = parts[1].ToLowerInvariant();
                foreach (var suffix in new[] { "", "_trim", "_pocket", "_lining" })
                {
                    var mat = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Art/Materials/jacket_{key}{suffix}.mat");
                    if (mat != null) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), $"jacket_{key}{suffix}"), mat);
                }
                importer.SaveAndReimport();
                jacket.wornPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            wardrobe.jackets.Add(jacket);
        }
        Debug.Log($"[Together] wardrobe: {wardrobe.jackets.Count} jackets, {wardrobe.jackets.FindAll(j => j.wornPrefab != null).Count} with a worn version");
    }
}
