"""Draw the original smiley and the multiresolution frames of its wink."""
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
art = ROOT / "App/Art"
store = ROOT / "Store/Assets"
scale = 4
def xy(box):
    return tuple(round(n * scale) for n in box)

def face(wink):
    image = Image.new("RGBA", xy((256, 256)))
    d = ImageDraw.Draw(image)
    d.ellipse(xy((7, 11, 249, 250)), fill="#B45A31")
    d.ellipse(xy((9, 7, 247, 240)), fill="#FFB534")
    d.ellipse(xy((16, 8, 241, 222)), fill="#FFCE48")
    d.ellipse(xy((40, 20, 197, 145)), fill="#FFDA58")
    for cx in (61, 195):
        d.ellipse(xy((cx-21, 134, cx+20, 154)), fill="#FF9B60")
    d.ellipse(xy((72, 82, 99, 119)), fill="#342535")
    eye = round(18 * (1-wink))
    if eye > 5:
        d.ellipse(xy((155, 101-eye, 182, 101+eye)), fill="#342535")
    else:
        d.arc(xy((153, 101, 188, 122)), 191, 347, fill="#342535", width=7*scale)
    d.chord(xy((65, 90, 193, 195)), start=17, end=163, fill="#452433")
    d.chord(xy((86, 142, 173, 189)), start=18, end=162, fill="#F37C83")
    return image.resize((256,256), Image.Resampling.LANCZOS)

tray = art / "Tray"
tray.mkdir(exist_ok=True)
sizes = [(n,n) for n in (16,20,24,32,40,48,64,128,256)]
frames = [face(t) for t in (0, 0.52, 1)]
for i, frame in enumerate(frames):
    frame.save(tray / f"Smile{i}.ico", sizes=sizes)
frames[0].resize((96,96),Image.Resampling.LANCZOS).save(art / "Mark.png")
frames[0].save(art / "DeclicEmoji.ico", sizes=sizes)
for name, size in [("Square44", 44), ("Square150", 150), ("StoreLogo", 50)]:
    frames[0].resize((size,size),Image.Resampling.LANCZOS).save(store / (name + ".png"))
