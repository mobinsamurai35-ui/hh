import numpy as np
def rot(ax,a):
    c,s=np.cos(a),np.sin(a); z=np.zeros_like(a); o=np.ones_like(a)
    M={'X':[[o,z,z],[z,c,-s],[z,s,c]],'Y':[[c,z,s],[z,o,z],[-s,z,c]],'Z':[[c,-s,z],[s,c,z],[z,z,o]]}[ax]
    return np.stack([np.stack(r,-1) for r in M],-2)
def load(p):
    L=open(p).read().split('\n'); names=[];par=[];off=[];ch=[];st=[];i=0
    while 'MOTION' not in L[i]:
        w=L[i].split()
        if w and w[0] in('ROOT','JOINT'): names.append(w[1]);par.append(st[-1] if st else -1);st.append(len(names)-1);off.append(None);ch.append([])
        elif w and w[0]=='End': st.append(-9)
        elif w and w[0]=='OFFSET':
            if st[-1]!=-9: off[st[-1]]=np.array(w[1:4],float)
        elif w and w[0]=='CHANNELS': ch[st[-1]]=w[2:]
        elif w and w[0]=='}': st.pop()
        i+=1
    n=int(L[i+1].split()[1]); dt=float(L[i+2].split()[2]); D=np.array([l.split() for l in L[i+3:i+3+n]],float); k=0; P=[];R=[]
    for j in range(len(names)):
        c=ch[j]; T=np.tile(off[j],(n,1)); M=np.tile(np.eye(3),(n,1,1))
        for q in c:
            v=D[:,k];k+=1
            if 'position' in q: T[:,'XYZ'.index(q[0])]=v
            else: M=M@rot(q[0],np.radians(v))
        if par[j]<0: P.append(T);R.append(M)
        else: P.append(P[par[j]]+np.einsum('nij,nj->ni',R[par[j]],T));R.append(R[par[j]]@M)
    return names,np.stack(P,1),np.stack(R,1),dt
