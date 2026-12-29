import subprocess,sys
from PIL import Image,ImageDraw,ImageFont
f=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf',22)
L=[('rifle','Rifle, your view'),('silenced','Rifle with silencer, your view'),('pistol','Pistol'),('mg','Machine gun'),('shotgun','Shotgun'),('sniper','Sniper rifle'),('launcher','Grenade launcher'),('rpg','RPG'),('tank','Tank cannon')]
T=[]
for k,t in L:
    im=Image.new('RGBA',(640,360),(0,0,0,0)); ImageDraw.Draw(im).text((14,12),t,font=f,fill='white',stroke_width=2,stroke_fill='black'); im.save(f'l_{k}.png')
    subprocess.run(['ffmpeg','-y','-loglevel','error','-framerate','30','-i',f'o/{k}_%03d.png','-i',f'l_{k}.png','-filter_complex','[0]scale=1280:720:flags=lanczos[a];[1]scale=1280:720[b];[a][b]overlay,format=yuv420p','-c:v','libx264','-crf','17','-r','30',f'out/{k}.mp4'],check=True); T.append(f"file 'out/{k}.mp4'")
open('list.txt','w').write('\n'.join(T)); subprocess.run('ffmpeg -y -loglevel error -f concat -safe 0 -i list.txt -c copy -movflags +faststart out/all-weapons.mp4',shell=True,check=True)
