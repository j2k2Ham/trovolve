# Issue #68: each decoder's measures against the first file's, by format: affLuma (as StandIn scores it), the mean difference
# in each channel, sharpness and time. Usage: python3 -I by_format.py <reference.jsonl> <decoder.jsonl>...
import json,sys,statistics as st
def load(p):
    out={}
    for l in open(p):
        d=json.loads(l)
        if 'error' in d: continue
        s=bytes.fromhex(d['sig']); n=len(s)//3
        luma=[0.299*s[i*3]+0.587*s[i*3+1]+0.114*s[i*3+2] for i in range(n)]
        rgb=[sum(s[i*3+k] for i in range(n))/n for k in range(3)]
        out[d['file']]=(d['fmt'],luma,rgb,d['lap'],d['ms'])
    return out
def stats(v):
    m=sum(v)/len(v); return m,(sum((x-m)**2 for x in v)/len(v))**.5
def aff(x,y):
    mx,sx=stats(x); my,sy=stats(y)
    if sx<1e-6 or sy<1e-6: return abs(mx-my)
    return sum(abs((a-mx)/sx-(b-my)/sy) for a,b in zip(x,y))/len(x)*(sx+sy)/2
ref=load(sys.argv[1])
for p in sys.argv[2:]:
    d=load(p); print('##',p.split('/')[-1])
    for f in ['Heic','Jpeg','Png']:
        k=[x for x in d if d[x][0]==f and x in ref]
        if not k: continue
        a=sorted(aff(d[x][1],ref[x][1]) for x in k)
        dm=[ [d[x][2][c]-ref[x][2][c] for x in k] for c in range(3)]
        lr=[d[x][3]/ref[x][3]-1 for x in k if ref[x][3]>0]
        ms=st.median(d[x][4] for x in k)
        print(f"  {f} ({len(k)}): affLuma median {st.median(a):.3f}, min {a[0]:.3f}, max {a[-1]:.3f}; mean RGB diff {', '.join(f'{st.mean(c):+.2f}' for c in dm)}; sharpness max |diff| {max(abs(r) for r in lr)*100:.1f}%; median ms {ms:.0f}")
