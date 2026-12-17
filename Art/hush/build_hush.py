# Hush: an original character. VRoid base + Poly Haven "Old Gas Mask" (CC0, Michal Wisniewski), remade with one visor.
import bpy,bmesh,sys,math,collections
import numpy as np
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
src,mask,out=sys.argv[sys.argv.index('--')+1:][:3]
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
bpy.ops.import_scene.vrm(filepath=src)
arm=next(o for o in bpy.data.objects if o.type=='ARMATURE')
body,hair,face=[bpy.data.objects[n] for n in('Body','Hair','Face')]
# the import is turned half round; straighten it so the front is -y everywhere
mw={o:o.matrix_world.copy() for o in(arm,body,hair,face)}
arm.data.transform(mw[arm]); arm.matrix_world=Matrix(); bpy.context.view_layer.update()
for o in(body,hair,face): o.data.transform(mw[o],shape_keys=True) if o.data.shape_keys else o.data.transform(mw[o]); o.matrix_world=Matrix()
bpy.context.view_layer.update()
print('HUSH front',round(min(v.co.y for v in face.data.vertices),3),'foot bone',[round(c,3) for c in arm.data.bones['J_Bip_L_Foot'].head_local],'same',all(abs(o.matrix_world[i][j]-(i==j))<1e-4 for o in(arm,body,hair,face) for i in range(4) for j in range(4)))
TEAL=np.array([.045,.27,.28])
def mt(m): return m.vrm_addon_extension.mtoon1
def pix(im):
    p=np.empty(im.size[0]*im.size[1]*4,dtype=np.float32); im.pixels.foreach_get(p); return p.reshape(-1,4)
def put(im,p): im.pixels.foreach_set(np.clip(p,0,1).ravel().astype(np.float32)); im.update(); im.pack()
def dye(im,col,ref=None,keep=0):
    p=pix(im); l=p[:,:3]@np.array([.3,.59,.11]); ref=ref or l[p[:,3]>.5].mean()
    p[:,:3]=p[:,:3]*keep+(1-keep)*np.clip(l/ref,0,2.2)[:,None]*np.array(col); put(im,p)
def mat(o,key): return next((i,m) for i,m in enumerate(o.data.materials) if key in m.name)
def dyem(o,key,col,shade,keep=0):
    _,m=mat(o,key); e=mt(m); dye(e.pbr_metallic_roughness.base_color_texture.index.source,col,keep=keep)
    e.extensions.vrmc_materials_mtoon.shade_color_factor=shade
dyem(body,'Tops_01_CLOTH_01',TEAL,(.45,.55,.68))
dyem(body,'Tops_01_CLOTH_02',(.09,.12,.13),(.6,.65,.75))
dyem(body,'Shoes_01',(.10,.13,.14),(.6,.65,.75))
dyem(body,'Onepiece_00_CLOTH_01',(.84,.80,.70),(.72,.68,.66))
dyem(body,'Onepiece_00_CLOTH_03',(.84,.80,.70),(.72,.68,.66))
dyem(body,'HairBack',(.80,.87,.86),(.7,.8,.85))
dyem(face,'FaceBrow',(.72,.78,.78),(1,1,1))
# --- coat: long, flared, torn into points
ci,_=mat(body,'Tops_01_CLOTH_01')
bm=bmesh.new(); bm.from_mesh(body.data)
fs=[f for f in bm.faces if f.material_index==ci and f.calc_center_median().z<1.3]
bmesh.ops.subdivide_edges(bm,edges=list({e for f in fs for e in f.edges}),cuts=2,use_grid_fill=True)
def tear(a):
    v=0
    for k,(n,amp,ph) in enumerate(((11,.17,.3),(23,.09,1.1),(47,.04,2.2))):
        u=(a/(2*math.pi)*n+ph)%1; v+=amp*abs(2*u-1)**1.4
    return v
HIP,OLD=1.36,.813
for v in {v for f in bm.faces if f.material_index==ci for v in f.verts}:
    z=v.co.z
    if z<HIP:
        arms=abs(v.co.x)>.45
        if arms: continue
        t=min(1,(HIP-z)/(HIP-OLD)); a=math.atan2(v.co.x,-(v.co.y-.02))%(2*math.pi)
        hem=.36+tear(a); v.co.z=HIP-t*(HIP-hem)
        k=1+.42*t**1.5; v.co.x*=k; v.co.y=.02+(v.co.y-.02)*k
bm.to_mesh(body.data); bm.free()
# --- hair: turned outwards and up, as if under water; its bones go with it
C=Vector((0,.06)); Z0=2.2
def drift(p):
    s=Z0-p.z
    if s<=0: return p.copy()
    d=Vector((p.x,p.y))-C; r=d.length or 1e-4; a=math.atan2(d.x,d.y)
    R=.05+.03*math.sin(a*5+1)**2; s*=1.75+.5*math.sin(a*7)
    f=min(s/R,math.pi*.86); rest=max(0,s-R*math.pi*.86)
    rr=r+R*(1-math.cos(f))+rest*.34; z=Z0-R*math.sin(f)+rest*.93
    a+=.35*rest*math.sin(a*3+rest*9)+.12*math.sin(rest*14)*min(1,rest*6)
    return Vector((C.x+rr*math.sin(a),C.y+rr*math.cos(a),z))
bm=bmesh.new(); bm.from_mesh(hair.data); bm.verts.ensure_lookup_table()
seen=set(); kill=[]; n=0
for v in bm.verts:
    if v in seen: continue
    st=[v]; seen.add(v); part=[]
    while st:
        q=st.pop(); part.append(q)
        for e in q.link_edges:
            w=e.other_vert(q)
            if w not in seen: seen.add(w); st.append(w)
    n+=1
    if any(q.co.y<-.035 and q.co.z<2.25 and abs(q.co.x)<.115 for q in part): kill+=part
kl=len(kill); bmesh.ops.delete(bm,geom=kill,context='VERTS')
for v in bm.verts: v.co=drift(v.co)
bm.to_mesh(hair.data); left=len(bm.verts); bm.free()
bpy.context.view_layer.objects.active=hair; hair.select_set(True)
try: bpy.ops.mesh.customdata_custom_splitnormals_clear()
except Exception as e: print('HUSH normals',e)
print('HUSH hair parts',n,'verts removed',kl,'left',left,'top',round(max(v.co.z for v in hair.data.vertices),3))
bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True); bpy.context.view_layer.objects.active=arm
bpy.ops.object.mode_set(mode='EDIT')
eb=[b for b in arm.data.edit_bones if b.name.startswith('J_Sec_Hair')]
new={b.name:(drift(b.head),drift(b.tail)) for b in eb}
for b in eb:
    h,t=new[b.name]
    if (t-h).length<.004: t=h+Vector((0,0,.01))
    b.head,b.tail=h,t
bpy.ops.object.mode_set(mode='OBJECT')
for g in arm.data.vrm_addon_extension.vrm0.secondary_animation.bone_groups:
    if any('Hair' in b.bone_name for b in g.bones): g.gravity_power=0; g.stiffiness=.35; g.drag_force=.25
# --- the mask
before=set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=mask)
mk=next(o for o in set(bpy.data.objects)-before if o.type=='MESH')
mk.data.transform(mk.matrix_world); mk.parent=None; mk.matrix_world=Matrix(); mk.name='Mask'
for o in set(bpy.data.objects)-before-{mk}: bpy.data.objects.remove(o)
bm=bmesh.new(); bm.from_mesh(mk.data); kind=bm.verts.layers.int.new('kind'); bm.verts.ensure_lookup_table(); seen=set(); parts=[]
weld=collections.defaultdict(list)
for v in bm.verts: weld[tuple(round(c,5) for c in v.co)].append(v)
for v in bm.verts:
    if v in seen: continue
    st=[v]; seen.add(v); part=[]
    while st:
        q=st.pop(); part.append(q)
        for w in [e.other_vert(q) for e in q.link_edges]+weld[tuple(round(c,5) for c in q.co)]:
            if w not in seen: seen.add(w); st.append(w)
    parts.append(part)
def box(p): return [(min(v.co[k] for v in p),max(v.co[k] for v in p)) for k in range(3)]
eyes=[];hose=[];can=[];rig=[]
for p in parts:
    b=box(p); cx=sum(b[0])/2
    if b[2][0]>-.04 and b[2][1]<.05 and b[1][1]<-.07 and .03<abs(cx)<.05: eyes+=p
    elif b[2][1]<-.75: can+=p
    elif b[2][0]<-.6 or b[2][1]<-.19: hose+=p
    else: rig+=p
print('HUSH mask parts',len(parts),'eyes',len(eyes),'hose',len(hose),'can',len(can),'face',len(rig))
for k,g in((1,rig),(2,hose),(3,can)):
    for v in g: v[kind]=k
bmesh.ops.delete(bm,geom=eyes,context='VERTS')
S=1.13
def tree(sel):
    vs=list(sel[0]); return BVHTree.FromPolygons(vs,sel[1])
fv=[v for v in bm.verts if v[kind]==1]; ix={v:i for i,v in enumerate(fv)}
mt1=BVHTree.FromPolygons([v.co*S for v in fv],[[ix[v] for v in f.verts] for f in bm.faces if f.verts[0][kind]==1])
gap=[]
for v in face.data.vertices:
    if v.co.y<.0:
        h=mt1.ray_cast(Vector((v.co.x,-1,v.co.z-2.192)),Vector((0,1,0)))[0]
        if h and h.y<-.03: gap.append(v.co.y-h.y)
Y=float(np.percentile(gap,1.5))-.006; OFF=Vector((0,Y,2.192))
print('HUSH face verts under mask',len(gap),'shift',round(Y,4),'poking',sum(g<Y for g in gap))
for v in bm.verts: v.co=v.co*S+(OFF if v[kind]==1 else Vector((0,Y,2.192)))
# body surface, to keep the hose outside the coat
dg=body.data; bt=BVHTree.FromPolygons([v.co for v in dg.vertices],[list(p.vertices) for p in dg.polygons])
def front(x,z):
    h=bt.ray_cast(Vector((x,-1,z)),Vector((0,1,0)))[0]; return h.y if h else -.1
hz=[v for v in bm.verts if v[kind]==2]; z1=max(v.co.z for v in hz); z0=min(v.co.z for v in hz)
bins=collections.defaultdict(list)
for v in hz: bins[min(19,int((z1-v.co.z)/(z1-z0)*20))].append(v.co)
cen=[(Vector(((min(c.x for c in b)+max(c.x for c in b))/2,(min(c.y for c in b)+max(c.y for c in b))/2))) for b in (bins.get(i) or bins[0] for i in range(20))]
rad=max((Vector((v.co.x,v.co.y))-cen[min(19,int((z1-v.co.z)/(z1-z0)*20))]).length for v in hz)
ST=Vector((cen[0].x,cen[0].y,z1)); HX,HZ=.235,1.22
pts=[]
for i in range(41):
    t=i/40; z=z1+(HZ-z1)*t; x=ST.x+(HX-ST.x)*(t*t*(3-2*t)); y=min(front(x-.03,z),front(x,z),front(x+.03,z))-rad-.012
    if abs(z-HZ)<.06: y=min(y,-.02)
    w=min(1,t*5); pts.append(Vector((x,ST.y*(1-w)+y*w,z)))
for _ in range(6): pts=[pts[0]]+[(pts[i-1]+pts[i]*2+pts[i+1])/4 for i in range(1,40)]+[pts[-1]]
# smoothing may pull it in: push out again
for i in range(8,41): pts[i].y=min(pts[i].y,front(pts[i].x,pts[i].z)-rad-.006)
def at(t):
    f=max(0,min(.9999,t))*40; i=int(f); p=pts[i].lerp(pts[i+1],f-i); a=pts[max(0,i-1)]; b=pts[min(40,i+2)]; return p,(b-a).normalized()
for v in hz:
    t=(z1-v.co.z)/(z1-z0); c=cen[min(19,int(t*20))]; p,d=at(t)
    q=Vector((0,0,-1)).rotation_difference(d); v.co=p+q@Vector((v.co.x-c.x,v.co.y-c.y,0))
cn=[v for v in bm.verts if v[kind]==3]; b=box(cn); top=Vector((sum(b[0])/2,sum(b[1])/2,b[2][1])); KS=.72
for v in cn: v.co=(v.co-top)*KS
cw=(b[1][1]-b[1][0])*KS/2
cy=min(pts[-1].y,min(front(HX+dx,HZ-dz) for dx in(-.06,0,.06) for dz in(.02,.1,.18))-cw-.005)
for v in cn: v.co+=Vector((HX,cy,HZ+.01))
for v in hz:
    t=(pts[0].z-v.co.z)/(pts[0].z-HZ)
    if t>.8: v.co.y+=(cy-pts[-1].y)*min(1,(t-.8)*5)
bm.to_mesh(mk.data); ks=[v[kind] for v in bm.verts]
for p in mk.data.polygons: p.use_smooth=True
# one wide visor
fv=[v for v in bm.verts if v[kind]==1]; ix={v:i for i,v in enumerate(fv)}
m2=BVHTree.FromPolygons([v.co for v in fv],[[ix[v] for v in f.verts] for f in bm.faces if f.verts[0][kind]==1]); bm.free()
W,H,ZC,CV=.088,.036,2.2,3.6
samp=[]
for i in range(-10,11):
    for j in range(-5,6):
        x,z=W*i/10,H*j/5; h=m2.ray_cast(Vector((x,-1,ZC+z)),Vector((0,1,0)))[0]
        if h: samp.append(h.y-CV*x*x)
top_=min(samp); near=[q for q in samp if q<top_+.045]; VY=top_-.004; print('HUSH visor over',len(near),'of',len(samp)); samp=near; print('HUSH visor y',round(VY,4),'spread',round(max(samp)-min(samp),4))
def rim(a,k=1):
    c,s=math.cos(a),math.sin(a); x=W*k*math.copysign(abs(c)**.6,c); z=H*k*math.copysign(abs(s)**.75,s)+.008*k*math.cos(2*a); return x,z
def simple(name,col,metal,rough,emit=None,tex=None):
    m=bpy.data.materials.new(name); m.use_nodes=True; b=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value=(*col,1); b.inputs['Metallic'].default_value=metal; b.inputs['Roughness'].default_value=rough
    if emit: b.inputs['Emission Color'].default_value=(*emit,1); b.inputs['Emission Strength'].default_value=1
    m.use_backface_culling=False; return m
glass=simple('Hush_Visor',(.01,.05,.055),.3,.08,(.01,.09,.09)); brass=simple('Hush_Brass',(.62,.42,.14),1,.32); cloth=simple('Hush_Collar',tuple(float(c)**2.2 for c in TEAL),0,.9)
def add(name,v,f,m,flip=False):
    me=bpy.data.meshes.new(name); me.from_pydata(v,[],f); me.materials.append(m); me.polygons.foreach_set('use_smooth',[True]*len(f))
    b=bmesh.new(); b.from_mesh(me); bmesh.ops.recalc_face_normals(b,faces=b.faces); b.to_mesh(me); b.free()
    o=bpy.data.objects.new(name,me); bpy.context.collection.objects.link(o); return o
N=64; v=[(0,VY-.004,ZC)]; f=[]
for r in range(1,9):
    for i in range(N):
        x,z=rim(2*math.pi*i/N,r/8); v.append((x,VY+CV*x*x-.004*(1-(r/8)**2),ZC+z))
for i in range(N): f.append((0,1+i,1+(i+1)%N))
for r in range(7):
    for i in range(N): a=1+r*N; f.append((a+i,a+N+i,a+N+(i+1)%N,a+(i+1)%N))
vis=add('Visor',v,f,glass)
def tube(path,r,m,name,closed=True,n=10):
    v=[];f=[];L=len(path)
    for i,p in enumerate(path):
        d=(path[(i+1)%L]-path[i-1]).normalized() if closed or 0<i<L-1 else (path[min(L-1,i+1)]-path[max(0,i-1)]).normalized()
        s=d.cross(Vector((0,1,0)) if abs(d.y)<.9 else Vector((1,0,0))).normalized(); u=d.cross(s)
        v+=[p+(s*math.cos(2*math.pi*k/n)+u*math.sin(2*math.pi*k/n))*r for k in range(n)]
    for i in range(L if closed else L-1):
        for k in range(n): a,b=i*n,((i+1)%L)*n; f.append((a+k,a+(k+1)%n,b+(k+1)%n,b+k))
    if not closed: f+=[tuple(range(n)),tuple(range((L-1)*n,L*n))]
    return add(name,v,f,m)
rp=[Vector((rim(2*math.pi*i/N)[0],VY+CV*rim(2*math.pi*i/N)[0]**2,ZC+rim(2*math.pi*i/N)[1])) for i in range(N)]
headp=[vis,tube(rp,.0052,brass,'Rim')]
sv=rp+[p+Vector((-p.x*.06,.034,0)) for p in rp]; headp.append(add('Skirt',sv,[(i,(i+1)%N,N+(i+1)%N,N+i) for i in range(N)],brass))
for i in range(0,N,8): # rivets
    p=rp[i]+Vector((0,-.004,0)); headp.append(tube([p,p+Vector((0,-.003,0))],.0032,brass,'Rivet',False,8))
# collar, open at the front, brass edge
v=[];f=[];K=48
for j in range(7):
    t=j/6
    for i in range(K+1):
        a=math.radians(38+284*i/K); q=abs(i/K*2-1); r=.088+.05*t**1.4; z=1.995+(.125-.05*q**3)*t
        v.append((r*1.08*math.sin(a),.045-r*math.cos(a),z))
for j in range(6):
    for i in range(K): a=j*(K+1)+i; f.append((a,a+1,a+K+2,a+K+1))
col=add('Collar',v,f,cloth); sm=col.modifiers.new('s','SOLIDIFY'); sm.thickness=.005; bpy.context.view_layer.objects.active=col; bpy.ops.object.modifier_apply(modifier='s')
chest=[col,tube([Vector(p) for p in v[-(K+1):]],.0035,brass,'Edge',False)]
def buckle(x,z,w,h):
    y=min(front(x+dx*w,z+dz*h) for dx in(-1,0,1) for dz in(-1,0,1))-.004
    c=[Vector((x+w*math.copysign(abs(math.cos(a))**.35,math.cos(a)),y,z+h*math.copysign(abs(math.sin(a))**.35,math.sin(a)))) for a in [2*math.pi*(i+.5)/24 for i in range(24)]]
    return [tube(c,.0042,brass,'Buckle'),tube([Vector((x-w,y-.004,z)),Vector((x+w*1.05,y-.005,z))],.0028,brass,'Prong',False)]
for z in(1.9,1.8,1.7): chest+=buckle(-.0,z,.03,.019)
hip=buckle(0,1.44,.04,.027)
# weights
BZ=[(2.13,'J_Bip_C_Head'),(2.02,'J_Bip_C_Neck'),(1.86,'J_Bip_C_UpperChest'),(1.7,'J_Bip_C_Chest'),(1.55,'J_Bip_C_Spine'),(1.42,'J_Bip_C_Hips')]
def wz(z):
    if z>=BZ[0][0]: return {BZ[0][1]:1}
    for (a,n1),(b,n2) in zip(BZ,BZ[1:]):
        if z>=b: t=(z-b)/(a-b); return {n1:t,n2:1-t}
    return {BZ[-1][1]:1}
def bind(o,fn):
    for i,v in enumerate(o.data.vertices):
        for n_,w in fn(i,v.co).items():
            if w>0: (o.vertex_groups.get(n_) or o.vertex_groups.new(name=n_)).add([i],w,'REPLACE')
bind(mk,lambda i,c:{'J_Bip_C_Head':1} if ks[i]==1 else {'J_Bip_C_Hips':1} if ks[i]==3 else wz(c.z))
for o in headp: bind(o,lambda i,c:{'J_Bip_C_Head':1})
for o in chest: bind(o,lambda i,c:{'J_Bip_C_UpperChest':1} if c.z>1.75 else wz(c.z))
for o in hip: bind(o,lambda i,c:{'J_Bip_C_Hips':1})
# mask colours: worn rubber, blue-black, smaller picture
for m in mk.data.materials:
    for nd in m.node_tree.nodes:
        if nd.type=='TEX_IMAGE' and nd.image:
            if nd.image.size[0]>1024: nd.image.scale(1024,1024)
            if 'diff' in nd.image.name.lower(): dye(nd.image,(.13,.17,.175),keep=.25); print('HUSH mask dyed')
            else: nd.image.pack()
bpy.ops.object.select_all(action='DESELECT')
for o in [mk]+headp+chest+hip: o.select_set(True)
bpy.context.view_layer.objects.active=mk; bpy.ops.object.join(); mk.name='HushGear'
mk.parent=arm; md=mk.modifiers.new('Armature','ARMATURE'); md.object=arm
# checks
g=BVHTree.FromPolygons([v.co for v in mk.data.vertices],[list(p.vertices) for p in mk.data.polygons])
coat=[v.co for v in body.data.vertices]; print('HUSH hem low',round(min(body.data.vertices[i].co.z for p in body.data.polygons if p.material_index==ci for i in p.vertices),3),'hose radius',round(rad,3),'hose inside coat',sum(1 for i,v in enumerate(mk.data.vertices) if i<len(ks) and ks[i]==2 and v.co.z<1.95 and v.co.y>front(v.co.x,v.co.z)),'of',ks.count(2),'can y',round(cy,3))
fr=[min(q[1] for q in [tuple(v.co) for v in o_.data.vertices]) for o_ in(face,mk)]; print('HUSH face front',round(fr[0],3),'gear front',round(fr[1],3),'hair under visor',sum(1 for v in hair.data.vertices if abs(v.co.x)<.08 and abs(v.co.z-2.2)<.03 and v.co.y<VY+.02))
print('HUSH unweighted',sum(1 for v in mk.data.vertices if not v.groups),'verts',len(mk.data.vertices))
bpy.ops.wm.save_as_mainfile(filepath=out.replace('.vrm','.blend'))
print('HUSH export',bpy.ops.export_scene.vrm(filepath=out))
