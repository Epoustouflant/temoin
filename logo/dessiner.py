"""Dessine le logo de Témoin et en tire l'icône de l'exe et les images de l'installeur.

Le logo : le point rouge du replay (le témoin) dans une flèche qui tourne à rebours, sur la plaque
sombre de l'overlay. Couleurs de src/Temoin/App.xaml.

    python3 logo/dessiner.py        (Pillow requis)

Produit :
    src/Temoin/Temoin.ico               icône de l'exe et de la zone de notification (16 à 256 px)
    installeur/assistant-petit-*.bmp    coin de l'assistant d'installation
    installeur/assistant-grand-*.bmp    bandeau de la dernière page de l'installeur
    logo/logo.png                       aperçu en 512 px
"""

import math
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

RACINE = Path(__file__).resolve().parent.parent

PLAQUE_HAUT = (30, 34, 44)
PLAQUE_BAS = (18, 20, 26)
FILET = (255, 255, 255, 26)
TEXTE = (238, 241, 245)
REC = (255, 59, 59)

SUR = 8  # suréchantillonnage, pour des bords lisses


def logo(taille: int, plaque: bool = True) -> Image.Image:
    """Le logo carré, en RGBA. Aux petites tailles, traits épaissis et flèche simplifiée."""
    t = taille * SUR
    u = t / 256  # unité : le dessin est pensé sur 256

    petit = taille <= 24
    image = Image.new("RGBA", (t, t), (0, 0, 0, 0))

    if plaque:
        # Plaque arrondie, éclaircie vers le haut.
        degrade = Image.new("RGBA", (t, t))
        d = ImageDraw.Draw(degrade)
        for y in range(t):
            k = y / (t - 1)
            d.line([(0, y), (t, y)], fill=tuple(round(h + (b - h) * k) for h, b in zip(PLAQUE_HAUT, PLAQUE_BAS)) + (255,))
        masque = Image.new("L", (t, t), 0)
        marge = 0 if petit else 8 * u
        rayon = (40 if petit else 52) * u
        ImageDraw.Draw(masque).rounded_rectangle([marge, marge, t - marge - 1, t - marge - 1], rayon, fill=255)
        image.paste(degrade, (0, 0), masque)
        if not petit:
            filet = Image.new("RGBA", (t, t), (0, 0, 0, 0))
            ImageDraw.Draw(filet).rounded_rectangle(
                [marge, marge, t - marge - 1, t - marge - 1], rayon, outline=FILET, width=max(SUR, round(3 * u)))
            image.alpha_composite(filet)

    c = t / 2
    # Flèche à rebours : un cercle ouvert en haut, pointe au bout de la course.
    rayon_fleche = (84 if petit else 80) * u
    epaisseur = (30 if petit else 20) * u
    debut, fin = 300, 240  # degrés, sens horaire de Pillow : l'ouverture est en haut
    d = ImageDraw.Draw(image)
    boite = [c - rayon_fleche - epaisseur / 2, c - rayon_fleche - epaisseur / 2,
             c + rayon_fleche + epaisseur / 2, c + rayon_fleche + epaisseur / 2]
    d.arc(boite, debut, fin, fill=TEXTE, width=round(epaisseur))
    # Bout arrondi à l'autre extrémité.
    a = math.radians(fin)
    bx, by = c + rayon_fleche * math.cos(a), c + rayon_fleche * math.sin(a)
    d.ellipse([bx - epaisseur / 2, by - epaisseur / 2, bx + epaisseur / 2, by + epaisseur / 2], fill=TEXTE)
    # Pointe : tangente au cercle, dans le sens inverse des aiguilles d'une montre.
    a = math.radians(debut)
    px, py = c + rayon_fleche * math.cos(a), c + rayon_fleche * math.sin(a)
    tx, ty = math.sin(a), -math.cos(a)  # direction de la course
    nx, ny = math.cos(a), math.sin(a)  # vers l'extérieur
    longueur = (52 if petit else 46) * u
    largeur = (40 if petit else 34) * u
    recul = 6 * u
    pointe = [
        (px + tx * (longueur - recul), py + ty * (longueur - recul)),
        (px - tx * recul + nx * largeur, py - ty * recul + ny * largeur),
        (px - tx * recul - nx * largeur, py - ty * recul - ny * largeur),
    ]
    d.polygon(pointe, fill=TEXTE)

    # Le témoin : point rouge et sa lueur.
    rayon_point = (44 if petit else 38) * u
    if not petit:
        lueur = Image.new("RGBA", (t, t), (0, 0, 0, 0))
        r = rayon_point * 1.5
        ImageDraw.Draw(lueur).ellipse([c - r, c - r, c + r, c + r], fill=REC + (110,))
        lueur = lueur.filter(ImageFilter.GaussianBlur(14 * u))
        image.alpha_composite(lueur)
        d = ImageDraw.Draw(image)
    d.ellipse([c - rayon_point, c - rayon_point, c + rayon_point, c + rayon_point], fill=REC)

    return image.resize((taille, taille), Image.LANCZOS)


def sur_fond(image: Image.Image, largeur: int, hauteur: int, fond, cote: int) -> Image.Image:
    """Logo de `cote` px centré sur un fond plein, pour les BMP de l'installeur (sans transparence)."""
    toile = Image.new("RGBA", (largeur, hauteur), fond + (255,))
    toile.alpha_composite(image.resize((cote, cote), Image.LANCZOS) if image.width != cote else image,
                          ((largeur - cote) // 2, (hauteur - cote) // 2))
    return toile.convert("RGB")


def main() -> None:
    tailles = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    icones = [logo(n) for n in tailles]
    icones[-1].save(RACINE / "src/Temoin/Temoin.ico", format="ICO",
                    sizes=[(n, n) for n in tailles], append_images=icones[:-1])
    logo(512).save(RACINE / "logo/logo.png")

    # Inno Setup choisit l'image la plus proche de l'échelle de l'écran (100 % à 250 %).
    for echelle in (100, 150, 200, 250):
        k = echelle / 100
        cote = round(55 * k)
        sur_fond(logo(cote), cote, cote, (255, 255, 255), cote).save(
            RACINE / f"installeur/assistant-petit-{echelle}.bmp")
        l, h = round(164 * k), round(314 * k)
        sur_fond(logo(round(120 * k)), l, h, PLAQUE_BAS, round(120 * k)).save(
            RACINE / f"installeur/assistant-grand-{echelle}.bmp")


if __name__ == "__main__":
    main()
