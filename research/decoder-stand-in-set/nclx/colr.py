import sys,struct,json,os,collections
def boxes(b,s,e):
    while s+8<=e:
        n,t=struct.unpack('>I4s',b[s:s+8]);h=8
        if n==1: n=struct.unpack('>Q',b[s+8:s+16])[0];h=16
        if n==0: n=e-s
        yield t.decode('latin1'),s+h,s+n; s+=n
def colrs(path):
    with open(path,'rb') as f: b=f.read(4_000_000)
    out=[]
    for t,s,e in boxes(b,0,len(b)):
        if t=='meta':
            for t2,s2,e2 in boxes(b,s+4,e):
                if t2=='iprp':
                    for t3,s3,e3 in boxes(b,s2,e2):
                        if t3=='ipco':
                            for t4,s4,e4 in boxes(b,s3,e3):
                                if t4=='colr':
                                    k=b[s4:s4+4].decode('latin1')
                                    if k=='nclx':
                                        p,tr,m=struct.unpack('>HHH',b[s4+4:s4+10]);fr=b[s4+10]>>7
                                        out.append(f'nclx {p}/{tr}/{m} full={fr}')
                                    else:
                                        icc=b[s4+4:e4]; desc=''
                                        # find desc tag text
                                        i=icc.find(b'desc')
                                        out.append(f'{k} {len(icc)}B')
                                    
    return out
if __name__=='__main__':
    for p in sys.argv[1:]: print(colrs(p))
