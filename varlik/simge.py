"""Uygulama simgesi: kobalt zemin, beyaz flaş bellek, gövdesinde onay işareti."""
from PIL import Image,ImageDraw
import sys
def ciz(n):
    k=8; S=n*k; g=Image.new('RGBA',(S,S),(0,0,0,0)); d=ImageDraw.Draw(g); u=S/256
    d.rounded_rectangle([0,0,S-1,S-1],56*u,fill=(23,55,255,255))
    d.rounded_rectangle([92*u,26*u,164*u,92*u],8*u,fill=(255,255,255,255))
    if n>=32:
        for x in (108,134): d.rectangle([x*u,46*u,(x+14)*u,62*u],fill=(23,55,255,255))
    d.rounded_rectangle([66*u,80*u,190*u,230*u],26*u,fill=(255,255,255,255))
    p=[(94*u,156*u),(119*u,181*u),(163*u,130*u)]; w=int(22*u); d.line(p,fill=(6,122,70,255),width=w,joint='curve')
    for x,y in p: d.ellipse([x-w/2,y-w/2,x+w/2,y+w/2],fill=(6,122,70,255))
    return g.resize((n,n),Image.LANCZOS)
b=[ciz(n) for n in (256,128,64,48,32,24,20,16)]; b[0].save(sys.argv[1],sizes=[(x.width,x.width) for x in b],append_images=b[1:]); b[0].save(sys.argv[2])
