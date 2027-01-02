"""Puts the finished pictures into assets/art, with 256 colors each (pip install imagequant pillow)."""
import glob,os,imagequant
from PIL import Image
OUT=os.environ.get('PICTURES','/tmp/pictures'); ART=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../assets/art')
for f in glob.glob(OUT+'/guns/*.png')+glob.glob(OUT+'/vehicles/*.png')+glob.glob(OUT+'/rgd5.png'):
    d=os.path.join(ART,os.path.relpath(f,OUT)); os.makedirs(os.path.dirname(d),exist_ok=True); imagequant.quantize_pil_image(Image.open(f).convert('RGBA'),dithering_level=.8,max_colors=256,min_quality=0,max_quality=95).save(d,optimize=True)
