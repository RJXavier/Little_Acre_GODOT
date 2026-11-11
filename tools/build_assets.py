"""Builds derived game art (icons, soil tiles) from the original project's sprite sheets."""
import os, sys
from PIL import Image, ImageDraw, ImageEnhance
# usage: python tools/build_assets.py <path to the original Unity project's Assets/Sprites/>
S=os.path.join(sys.argv[1] if len(sys.argv)>1 else 'Assets/Sprites','')
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','assets','')
OW=Image.open(S+'Overworld.png').convert('RGBA')
CR=Image.open(S+'crops.png').convert('RGBA')
ORE=Image.open(S+'ItemIcons/ore.png').convert('RGBA')
PJ=Image.open(S+'IconsPJ.png').convert('RGBA')
def fit32(img, scale=None):
    bb=img.getbbox(); img=img.crop(bb) if bb else img
    if scale is None:
        scale=1
        while img.width*(scale+1)<=30 and img.height*(scale+1)<=30: scale+=1
        if img.width>32 or img.height>32:
            f=min(30/img.width,30/img.height); img=img.resize((max(1,int(img.width*f)),max(1,int(img.height*f))),Image.NEAREST); scale=1
    img=img.resize((img.width*scale,img.height*scale),Image.NEAREST)
    out=Image.new('RGBA',(32,32)); out.alpha_composite(img,((32-img.width)//2,(32-img.height)//2)); return out
def save(name,img): img.save(OUT+'icons/'+name+'.png')
# tools
save('axe',fit32(Image.open(S+'W_Axe001.png').convert('RGBA')))
save('pickaxe',fit32(PJ.crop((0,0,32,32))))
save('hoe',fit32(PJ.crop((0,128,32,160))))
# watering can (original pixel art, 16x16 -> 32x32)
can=["................",
     "................",
     "......####......",
     ".....#....#.....",
     "....#......#....",
     "...##########...",
     "#..#bbbbbbbb#...",
     "##.#bBBBBBBb#...",
     ".###bBBBBBBb#..#",
     "..##bBBBBBBb####",
     "...#bBBBBBBb###.",
     "...#bBBBBBBb#...",
     "...#bbbbbbbb#...",
     "....########....",
     "................",
     "................"]
pal={'#':(40,48,64,255),'b':(70,110,170,255),'B':(110,160,220,255)}
im=Image.new('RGBA',(16,16))
for y,row in enumerate(can):
    for x,c in enumerate(row):
        if c in pal: im.putpixel((x,y),pal[c])
save('watering_can',im.resize((32,32),Image.NEAREST))
# resources
save('wood',fit32(OW.crop((48,80,96,96))))
save('stone',fit32(Image.open(S+'ItemIcons/I_Rock01.png').convert('RGBA')))
save('iron_ore',fit32(ORE.crop((36,294,60,313))))
save('iron_ingot',fit32(ORE.crop((227,358,250,377))))
save('chest',fit32(Image.open(S+'chest2.png').convert('RGBA').crop((1,0,31,32))))
save('smelter',fit32(Image.open(S+'ItemIcons/furnace2.png').convert('RGBA').crop((0,0,64,96))))
save('stone_pile',fit32(OW.crop((68,25,94,47))))
save('coin',fit32(Image.open(S+'objects.png').convert('RGBA').crop((0,64,16,80)),2))
# crops: produce icon col x, top row
crops={'potato':0,'carrot':192,'beet':288,'pepper':608,'pumpkin':864,'melon':736}
seed=Image.open(S+'I_C_Nut.png').convert('RGBA')
for k,x in crops.items():
    prod=fit32(CR.crop((x,0,x+32,32)))
    save(k,prod)
    # seed packet: paper packet + mini produce + seed
    pk=Image.new('RGBA',(32,32)); d=ImageDraw.Draw(pk)
    d.rectangle((6,3,25,29),fill=(232,214,170,255),outline=(92,64,40,255))
    d.rectangle((6,3,25,7),fill=(186,150,96,255),outline=(92,64,40,255))
    mini=prod.crop(prod.getbbox()); mini.thumbnail((16,14),Image.NEAREST)
    pk.alpha_composite(mini,(16-mini.width//2,10+(14-mini.height)//2))
    s2=seed.crop(seed.getbbox()).resize((8,8),Image.NEAREST); pk.alpha_composite(s2,(19,21))
    save(k+'_seeds',pk)
# soil tiles (16x16): tilled, watered
soil=OW.crop((16,560,32,576))
wet=ImageEnhance.Brightness(soil).enhance(0.62)
r,g,b,a=wet.split(); b=b.point(lambda v:min(255,int(v*1.25))); wet=Image.merge('RGBA',(r,g,b,a))
sheet=Image.new('RGBA',(32,16)); sheet.alpha_composite(soil,(0,0)); sheet.alpha_composite(wet,(16,0))
sheet.save(OUT+'sprites/soil.png')
print('icons:',sorted(os.listdir(OUT+'icons')))
