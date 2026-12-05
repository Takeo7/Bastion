"""
The board's cells after the 0.10.1's atlas (13 × 13, all taken; tools/ui/synty-board-icons.py made it): a 14th row
in unity/Bastion/Assets/Bastion/UI/Resources/Board/grey.png and dark.png, the same silhouettes (a Synty sprite's alpha,
grey for an unlocked cell, dark for a chosen one), from index 169 (BoardIconIndex, whose Rows says 14). Each new icon
is one or two Synty sprites composed (UI, 0.14.27: the ring 7's «Segunda arma» and «Dos manos», cuadro 240). Run it
again to redraw the row: the 13 rows above are kept as they are.

  /usr/bin/python3 tools/ui/board-icons-row.py   (needs Pillow; the sprites from assets-src/synty, not in git)
"""
import os
from PIL import Image, ImageFilter, ImageOps

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
MH = os.path.join(ROOT, 'assets-src/synty/INTERFACE_MilitaryCombatHUD_SourceFiles/Sprites')
BADGE = f'{MH}/Badges/SPR_MilitaryCombat_Badge_Element_'
OUT = os.path.join(ROOT, 'unity/Bastion/Assets/Bastion/UI/Resources/Board')

SIZE, COLS, ROWS = 128, 13, 13
# Each glyph a little bolder on its 1400 px canvas (under a pixel at 128): two thin rifles were a smudge in a 20 px cell.
GROW = 9
GREY, DARK = (0x8E, 0x94, 0x8F), (0x0D, 0x0F, 0x10)

# cell id: its sprites, each (path, turned by degrees, x, y[, mirrored]) on a 1400 px canvas; in the order of the row
# (169, 170…).
ICONS = {
    # Two long guns side by side, slanted to fill the hexagon (Crossfire's are crossed; one over the other, flat, was two
    # lines at the board's 26 px).
    'secondGun': [(f'{BADGE}Rifle_02_Silver.png', 0, 650, 700), (f'{BADGE}Rifle_02_Silver.png', 0, 760, 700)],
    # A blade in each hand: Grip's fist with its knife, twice, the blades up and the fists apart (two knives alone, in a
    # V, read as a letter at 26 px; Elbow Room's machetes are crossed).
    'twoHands': [(f'{BADGE}Fist_02_Silver.png', 90, 550, 700), (f'{BADGE}Fist_02_Silver.png', -90, 850, 700, True)],
}


def alpha(path: str) -> Image.Image:
    a = Image.open(path).convert('RGBA').getchannel('A')
    h = a.histogram()
    if sum(h[1:200]) > 0.3 * sum(h[200:]):  # a soft glow round a badge: keep the solid core
        a = a.point(lambda v: 0 if v < 190 else min(255, (v - 190) * 4))
    box = a.getbbox()
    return a.crop(box) if box else a


def glyph(parts) -> Image.Image:
    c = Image.new('L', (1400, 1400), 0)
    for path, turn, x, y, *mirrored in parts:
        a = alpha(path)
        if mirrored and mirrored[0]:
            a = ImageOps.mirror(a)
        if turn:
            a = a.rotate(turn, Image.BICUBIC, expand=True)
        c.paste(Image.new('L', a.size, 255), (x - a.width // 2, y - a.height // 2), a)
    c = c.filter(ImageFilter.MaxFilter(GROW))
    c = c.crop(c.getbbox())
    c.thumbnail((SIZE - 12, SIZE - 12), Image.LANCZOS)
    return c


def tinted(a: Image.Image, rgb: tuple) -> Image.Image:
    t = Image.new('RGBA', a.size, rgb + (0,))
    t.putalpha(a)
    return t


def main() -> None:
    for name, rgb in (('grey', GREY), ('dark', DARK)):
        path = os.path.join(OUT, f'{name}.png')
        old = Image.open(path).convert('RGBA')
        im = Image.new('RGBA', (COLS * SIZE, (ROWS + 1) * SIZE), (0, 0, 0, 0))
        im.paste(old.crop((0, 0, COLS * SIZE, ROWS * SIZE)), (0, 0))
        for i, parts in enumerate(ICONS.values()):
            a = glyph(parts)
            im.alpha_composite(tinted(a, rgb), (i * SIZE + (SIZE - a.width) // 2, ROWS * SIZE + (SIZE - a.height) // 2))
        im.save(path)
    print('row 14:', ', '.join(f'{cid} {COLS * ROWS + i}' for i, cid in enumerate(ICONS)))


if __name__ == '__main__':
    main()
