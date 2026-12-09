# Extract main steel members from a Tekla IFC2x3 export -> JSON (profile, material, name, endpoints via PCA of brep vertices)
import sys, json, numpy as np, ifcopenshell, ifcopenshell.geom, ifcopenshell.util.element as U
f=ifcopenshell.open(sys.argv[1]); keep=set(sys.argv[3].split(",")) if len(sys.argv)>3 else None
st=ifcopenshell.geom.settings(); st.set("use-world-coords",True)
out=[]
for t in ("IfcColumn","IfcBeam","IfcMember"):
    for e in f.by_type(t):
        if keep and e.Name not in keep: continue
        try: sh=ifcopenshell.geom.create_shape(st,e)
        except Exception: continue
        v=np.array(sh.geometry.verts).reshape(-1,3)*1000.0
        c=v.mean(0); u,s,vt=np.linalg.svd(v-c,full_matrices=False); ax=vt[0]
        if ax[np.argmax(abs(ax))]<0: ax=-ax
        p=(v-c)@ax; a=c+ax*p.min(); b=c+ax*p.max()
        ps=U.get_psets(e); q=ps.get("Tekla Quantity",{})
        mat=None
        for r in e.HasAssociations or []:
            if r.is_a("IfcRelAssociatesMaterial"): mat=getattr(r.RelatingMaterial,"Name",None)
        out.append(dict(guid=e.GlobalId,ifc=t,name=e.Name,profile=e.Description,material=mat,
            length=q.get("Length"),weight=q.get("Weight"),start=[round(x,1) for x in a],end=[round(x,1) for x in b]))
json.dump(out,open(sys.argv[2],"w"),indent=1)
print(len(out))
