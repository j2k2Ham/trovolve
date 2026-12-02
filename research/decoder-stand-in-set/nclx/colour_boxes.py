import sys,struct,os,json,collections
from colr import boxes
def parse(path):
    with open(path,'rb') as f: b=f.read(4_000_000)
    props=[];ipma={};pitm=None;items={};refs=[]
    for t,s,e in boxes(b,0,len(b)):
        if t!='meta': continue
        for t2,s2,e2 in boxes(b,s+4,e):
            if t2=='pitm':
                v=b[s2]; pitm=struct.unpack('>H' if v==0 else '>I',b[s2+4:s2+6 if v==0 else s2+8])[0]
            if t2=='iinf':
                v=b[s2]; off=s2+4+(2 if v==0 else 4)
                for t3,s3,e3 in boxes(b,off,e2):
                    if t3=='infe':
                        v3=b[s3]; 
                        if v3>=2:
                            iid=struct.unpack('>H',b[s3+4:s3+6])[0]; typ=b[s3+8:s3+12].decode('latin1')
                            items[iid]=typ
            if t2=='iref':
                v=b[s2]; p=s2+4
                for t3,s3,e3 in boxes(b,p,e2):
                    fr=struct.unpack('>H',b[s3:s3+2])[0]; n=struct.unpack('>H',b[s3+2:s3+4])[0]
                    to=[struct.unpack('>H',b[s3+4+2*i:s3+6+2*i])[0] for i in range(n)]
                    refs.append((t3,fr,to))
            if t2=='iprp':
                for t3,s3,e3 in boxes(b,s2,e2):
                    if t3=='ipco':
                        for t4,s4,e4 in boxes(b,s3,e3):
                            if t4=='colr':
                                k=b[s4:s4+4].decode('latin1')
                                if k=='nclx':
                                    p_,tr,m=struct.unpack('>HHH',b[s4+4:s4+10]); props.append(f'nclx {p_}/{tr}/{m}')
                                else:
                                    icc=b[s4+4:e4]; props.append(f'prof {len(icc)}B '+icc[48+0:48+0].decode('latin1'))
                            else: props.append(t4)
                    if t3=='ipma':
                        v=b[s3]; fl=struct.unpack('>I',b[s3:s3+4])[0]&0xffffff
                        n=struct.unpack('>I',b[s3+4:s3+8])[0]; p=s3+8
                        for _ in range(n):
                            if v<1: iid=struct.unpack('>H',b[p:p+2])[0]; p+=2
                            else: iid=struct.unpack('>I',b[p:p+4])[0]; p+=4
                            c=b[p]; p+=1; L=[]
                            for _ in range(c):
                                if fl&1: x=struct.unpack('>H',b[p:p+2])[0]&0x7fff; p+=2
                                else: x=b[p]&0x7f; p+=1
                                L.append(x)
                            ipma[iid]=L
    return pitm,items,props,ipma,refs
def describe(path):
    pitm,items,props,ipma,refs=parse(path)
    def colr_of(i): return [props[x-1] for x in ipma.get(i,[]) if x and props[x-1].startswith(('nclx','prof'))]
    out={'primary':(items.get(pitm),colr_of(pitm))}
    # tiles of primary
    tiles=[to for t,fr,to in refs if t=='dimg' and fr==pitm]
    if tiles: out['tile0']=colr_of(tiles[0][0])
    aux=[fr for t,fr,to in refs if t=='auxl' and pitm in to]
    out['aux']=[(items.get(a),colr_of(a)) for a in aux]
    return out
if __name__=='__main__':
    for p in sys.argv[1:]: print(json.dumps(describe(p)))
