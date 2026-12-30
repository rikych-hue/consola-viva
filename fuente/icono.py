from PIL import Image, ImageDraw
im=Image.new("RGBA",(512,512),(0,0,0,0)); d=ImageDraw.Draw(im)
d.rounded_rectangle((16,16,496,496),90,fill=(44,47,53),outline=(150,88,44),width=22)
for x,y,c in((140,300,(255,176,52)),(256,180,(92,184,255)),(372,250,(255,84,70))):
    d.rounded_rectangle((x-10,90,x+10,422),10,fill=(12,12,14)); d.rounded_rectangle((x-46,y-34,x+46,y+34),12,fill=(225,226,229)); d.rectangle((x-46,y-7,x+46,y+7),fill=c)
im.save("mezcladora.ico",sizes=[(s,s) for s in(16,24,32,48,64,128,256)])
