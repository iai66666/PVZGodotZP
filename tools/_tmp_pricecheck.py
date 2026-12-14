from PIL import Image
im=Image.open(r"D:\all\项目\PVZGodotZP\shots\r2\final2-battle-60.png").convert("RGB"); px=im.load()
# price digits in bottom strip of packet: screen x 95..145, y 55..78; black ink only near bottom strip
xs=[];ys=[]
for y in range(56,78):
    for x in range(96,140):
        r,g,b=px[x,y]
        if max(r,g,b)<60: xs.append(x);ys.append(y)
print("price bbox", (min(xs),min(ys),max(xs),max(ys)))
# sun icon in packet bottom right bright bbox
sx=[];sy=[]
for y in range(55,78):
    for x in range(120,145):
        r,g,b=px[x,y]
        if r>200 and g>160 and b<130: sx.append(x);sy.append(y)
print("packet sun bbox", (min(sx),min(sy),max(sx),max(sy)) if sx else None)
