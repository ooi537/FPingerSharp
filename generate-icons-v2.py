#!/usr/bin/env python3
"""
Generate professional Huawei and H3C network device icons (256x256 RGBA PNG).
Modern flat-design style with subtle gradients and shadows.
"""
import os
import math
from PIL import Image, ImageDraw, ImageFilter

SIZE = 256
PAD = 20  # padding around the icon content

# ── Brand color palettes ───────────────────────────────────────
HUAWEI = {
    "primary":   (206, 17, 38),      # Huawei red
    "secondary": (40, 40, 40),      # dark gray
    "accent":    (255, 255, 255),   # white
    "light":     (245, 230, 230),   # very light red tint
    "dark":      (140, 10, 20),     # darker red for shadows
    "gradient1": (220, 40, 50),     # lighter red for gradient
    "gradient2": (180, 10, 25),     # darker red for gradient
}

H3C = {
    "primary":   (0, 102, 204),     # H3C blue
    "secondary": (40, 40, 40),
    "accent":    (255, 255, 255),
    "light":     (225, 238, 252),
    "dark":      (0, 60, 130),
    "gradient1": (30, 120, 220),
    "gradient2": (0, 80, 170),
}


def _new_canvas():
    return Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))


def _draw_shadow(draw, xy, radius, blur=8):
    """Draw a subtle drop shadow."""
    shadow = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow)
    sd.rounded_rectangle(xy, radius=radius, fill=(0, 0, 0, 40))
    shadow = shadow.filter(ImageFilter.GaussianBlur(radius=blur))
    return shadow


def _draw_gradient_rect(draw, xy, radius, c1, c2, vertical=True):
    """Draw a rounded rectangle with vertical gradient fill."""
    x1, y1, x2, y2 = xy
    w = x2 - x1
    h = y2 - y1
    for i in range(h if vertical else w):
        t = i / max(1, (h if vertical else w) - 1)
        r = int(c1[0] + (c2[0] - c1[0]) * t)
        g = int(c1[1] + (c2[1] - c1[1]) * t)
        b = int(c1[2] + (c2[2] - c1[2]) * t)
        if vertical:
            draw.line([(x1, y1 + i), (x2, y1 + i)], fill=(r, g, b, 255))
        else:
            draw.line([(x1 + i, y1), (x1 + i, y2)], fill=(r, g, b, 255))


def _rounded_rect_with_shadow(img, xy, radius, fill, outline=None, outline_width=0, shadow=True):
    """Draw a rounded rectangle with optional shadow and outline."""
    draw = ImageDraw.Draw(img)
    if shadow:
        shadow_img = _draw_shadow(draw, xy, radius)
        img.paste(shadow_img, (0, 0), shadow_img)
    if isinstance(fill, tuple) and len(fill) == 3:
        fill = fill + (255,)
    draw.rounded_rectangle(xy, radius=radius, fill=fill, outline=outline, width=outline_width)


def _draw_router(draw, p):
    """Router: rounded rectangle body with antennas and port indicators."""
    # Main body
    body = [PAD + 10, 70, SIZE - PAD - 10, 190]
    _rounded_rect_with_shadow(draw._image, body, 16, p["gradient1"])
    d2 = ImageDraw.Draw(draw._image)
    # Top accent line
    d2.rounded_rectangle([PAD + 10, 70, SIZE - PAD - 10, 78], radius=4, fill=p["accent"])
    # Antennas
    for x in (70, 128, 186):
        d2.line([(x, 70), (x, 35)], fill=p["secondary"], width=3)
        d2.ellipse([x - 6, 25, x + 6, 37], fill=p["secondary"])
    # LED indicators
    for i, x in enumerate(range(55, 200, 28)):
        color = p["accent"] if i % 2 == 0 else p["dark"]
        d2.ellipse([x - 4, 88, x + 4, 96], fill=color)
    # Port slots
    for x in range(55, 200, 22):
        d2.rectangle([x, 105, x + 14, 125], fill=p["accent"], outline=p["secondary"], width=1)
    # Bottom label strip
    d2.rounded_rectangle([PAD + 10, 155, SIZE - PAD - 10, 190], radius=0, fill=p["secondary"])
    d2.rounded_rectangle([PAD + 10, 155, SIZE - PAD - 10, 158], radius=0, fill=p["primary"])


def _draw_switch(draw, p):
    """Switch: wide flat rectangle with port grid."""
    body = [PAD + 5, 75, SIZE - PAD - 5, 185]
    _rounded_rect_with_shadow(draw._image, body, 12, p["gradient1"])
    d2 = ImageDraw.Draw(draw._image)
    # Top accent
    d2.rounded_rectangle([PAD + 5, 75, SIZE - PAD - 5, 82], radius=4, fill=p["accent"])
    # Port grid (2 rows x 8 cols)
    for row in range(2):
        for col in range(8):
            x = 40 + col * 24
            y = 98 + row * 32
            d2.rectangle([x, y, x + 16, y + 22], fill=p["accent"], outline=p["secondary"], width=1)
    # LED strip
    for i in range(8):
        x = 40 + i * 24 + 4
        d2.ellipse([x, 84, x + 8, 92], fill=p["accent"])
    # Bottom label
    d2.rounded_rectangle([PAD + 5, 160, SIZE - PAD - 5, 185], radius=0, fill=p["secondary"])


def _draw_firewall(draw, p):
    """Firewall: brick wall with padlock."""
    body = [PAD + 10, 40, SIZE - PAD - 10, 216]
    _rounded_rect_with_shadow(draw._image, body, 10, p["gradient1"])
    d2 = ImageDraw.Draw(draw._image)
    # Brick pattern
    for row in range(6):
        y = 50 + row * 28
        offset = 20 if row % 2 == 0 else 0
        for col in range(-1, 5):
            x = PAD + 10 + col * 40 + offset
            d2.line([(x, y), (x + 40, y)], fill=p["dark"], width=1)
        d2.line([(PAD + 10, y), (SIZE - PAD - 10, y)], fill=p["dark"], width=1)
    # Padlock
    lock_body = [100, 105, 156, 165]
    d2.rounded_rectangle(lock_body, radius=8, fill=p["accent"], outline=p["secondary"], width=2)
    d2.arc([108, 82, 148, 122], 180, 360, fill=p["secondary"], width=4)
    d2.ellipse([120, 122, 136, 138], fill=p["secondary"])
    d2.line([(128, 138), (128, 155)], fill=p["secondary"], width=2)


def _draw_server(draw, p):
    """Server: rack with 3 units, LEDs and vents."""
    for i in range(3):
        y = PAD + 10 + i * 72
        body = [PAD + 10, y, SIZE - PAD - 10, y + 62]
        _rounded_rect_with_shadow(draw._image, body, 8, p["gradient1"])
        d2 = ImageDraw.Draw(draw._image)
        # LEDs
        for j, x in enumerate(range(50, 110, 20)):
            color = p["accent"] if j < 2 else p["dark"]
            d2.ellipse([x, y + 18, x + 10, y + 28], fill=color)
        # Vent slots
        for x in range(130, 210, 10):
            d2.line([(x, y + 12), (x, y + 50)], fill=p["secondary"], width=2)
        # Divider
        if i < 2:
            d2.line([(PAD + 10, y + 62), (SIZE - PAD - 10, y + 62)], fill=p["dark"], width=1)


def _draw_workstation(draw, p):
    """Workstation: monitor with screen content."""
    body = [PAD + 10, PAD + 10, SIZE - PAD - 10, 170]
    _rounded_rect_with_shadow(draw._image, body, 10, p["gradient1"])
    d2 = ImageDraw.Draw(draw._image)
    # Screen
    screen = [PAD + 22, PAD + 22, SIZE - PAD - 22, 150]
    d2.rounded_rectangle(screen, radius=6, fill=p["accent"])
    # Screen content lines
    for i, y in enumerate(range(40, 130, 18)):
        w = 60 + (i * 25) % 120
        d2.line([(PAD + 35, y), (PAD + 35 + w, y)], fill=p["primary"], width=3)
    # Stand
    d2.rectangle([110, 170, 146, 200], fill=p["secondary"])
    d2.rounded_rectangle([70, 200, 186, 220], radius=6, fill=p["secondary"])


def _draw_laptop(draw, p):
    """Laptop: screen + keyboard base."""
    # Screen
    screen = [40, PAD + 10, 216, 165]
    _rounded_rect_with_shadow(draw._image, screen, 8, p["gradient1"])
    d2 = ImageDraw.Draw(draw._image)
    d2.rounded_rectangle([54, PAD + 24, 202, 151], radius=4, fill=p["accent"])
    # Screen content
    for i, y in enumerate(range(40, 130, 18)):
        w = 50 + (i * 30) % 100
        d2.line([(65, y), (65 + w, y)], fill=p["primary"], width=3)
    # Keyboard base
    base = [20, 165, 236, 210]
    d2.rounded_rectangle(base, radius=10, fill=p["secondary"])
    d2.rounded_rectangle([20, 165, 236, 170], radius=4, fill=p["primary"])
    # Key dots
    for row in range(2):
        for col in range(8):
            x = 36 + col * 24
            y = 178 + row * 16
            d2.rectangle([x, y, x + 18, y + 10], fill=p["primary"], outline=p["dark"], width=1)


def _draw_printer(draw, p):
    """Printer: paper output + main body + tray."""
    # Paper output
    d2 = ImageDraw.Draw(draw._image)
    d2.rectangle([60, PAD + 5, 196, 35], fill=p["accent"], outline=p["secondary"], width=2)
    d2.rectangle([70, 12, 186, 28], fill=p["light"], outline=p["secondary"], width=1)
    # Main body
    body = [PAD + 10, 35, SIZE - PAD - 10, 195]
    _rounded_rect_with_shadow(draw._image, body, 12, p["gradient1"])
    d2 = ImageDraw.Draw(draw._image)
    # Control panel
    d2.rounded_rectangle([40, 55, 120, 95], radius=6, fill=p["secondary"])
    d2.ellipse([50, 63, 68, 81], fill=p["accent"])
    d2.ellipse([80, 63, 98, 81], fill=p["dark"])
    # Paper tray
    d2.rounded_rectangle([50, 145, 206, 185], radius=6, fill=p["secondary"], outline=p["dark"], width=2)
    d2.rectangle([70, 155, 186, 175], fill=p["accent"])


def _draw_generic(draw, p):
    """Generic device: hexagon with center dot."""
    cx, cy = SIZE // 2, SIZE // 2
    r = 85
    points = []
    for i in range(6):
        angle = math.pi / 3 * i - math.pi / 2
        points.append((cx + r * math.cos(angle), cy + r * math.sin(angle)))
    # Shadow
    shadow = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow)
    shadow_pts = [(x + 3, y + 3) for x, y in points]
    sd.polygon(shadow_pts, fill=(0, 0, 0, 40))
    shadow = shadow.filter(ImageFilter.GaussianBlur(radius=6))
    draw._image.paste(shadow, (0, 0), shadow)
    # Hexagon
    d2 = ImageDraw.Draw(draw._image)
    d2.polygon(points, fill=p["gradient1"], outline=p["dark"], width=2)
    # Inner circle
    d2.ellipse([cx - 30, cy - 30, cx + 30, cy + 30], fill=p["accent"], outline=p["secondary"], width=2)
    d2.ellipse([cx - 10, cy - 10, cx + 10, cy + 10], fill=p["primary"])


def _draw_network(draw, p):
    """Network: cloud shape with network nodes."""
    cx, cy = 128, 115
    circles = [
        (cx - 50, cy + 20, 45),
        (cx - 20, cy - 10, 50),
        (cx + 20, cy - 5, 48),
        (cx + 50, cy + 20, 42),
        (cx, cy + 30, 55),
    ]
    # Shadow
    shadow = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow)
    for x, y, r in circles:
        sd.ellipse([x - r + 3, y - r + 3, x + r + 3, y + r + 3], fill=(0, 0, 0, 35))
    shadow = shadow.filter(ImageFilter.GaussianBlur(radius=8))
    draw._image.paste(shadow, (0, 0), shadow)
    # Cloud
    d2 = ImageDraw.Draw(draw._image)
    for x, y, r in circles:
        d2.ellipse([x - r, y - r, x + r, y + r], fill=p["gradient1"], outline=p["dark"], width=2)
    # Network nodes
    nodes = [(cx - 30, cy + 10), (cx + 30, cy + 10), (cx, cy - 20)]
    for x, y in nodes:
        d2.ellipse([x - 8, y - 8, x + 8, y + 8], fill=p["accent"], outline=p["secondary"], width=2)
    d2.line([(cx - 30, cy + 10), (cx + 30, cy + 10)], fill=p["accent"], width=3)
    d2.line([(cx, cy - 20), (cx - 30, cy + 10)], fill=p["accent"], width=3)
    d2.line([(cx, cy - 20), (cx + 30, cy + 10)], fill=p["accent"], width=3)


def _draw_communication(draw, p):
    """Communication: antenna tower with signal waves."""
    d2 = ImageDraw.Draw(draw._image)
    # Tower
    d2.line([(128, 215), (128, 45)], fill=p["secondary"], width=6)
    # Cross bars
    for y in (65, 105, 145):
        w = 35 + (215 - y) // 5
        d2.line([(128 - w, y), (128 + w, y)], fill=p["primary"], width=4)
    # Signal waves
    for r in (30, 55, 80):
        d2.arc([128 - r, 15, 128 + r, 95], 200, 340, fill=p["primary"], width=3)
    # Base
    d2.rounded_rectangle([80, 210, 176, 240], radius=6, fill=p["secondary"])


def _draw_satellite(draw, p):
    """Satellite: dish with signal dot and support."""
    d2 = ImageDraw.Draw(draw._image)
    # Dish
    d2.ellipse([40, 35, 216, 195], fill=p["gradient1"], outline=p["dark"], width=3)
    d2.ellipse([70, 65, 186, 165], fill=p["accent"], outline=p["secondary"], width=2)
    d2.ellipse([110, 105, 146, 141], fill=p["primary"])
    # Support
    d2.line([(128, 195), (128, 225)], fill=p["secondary"], width=6)
    d2.rounded_rectangle([90, 225, 166, 245], radius=6, fill=p["secondary"])


def _draw_internet_server(draw, p):
    """Internet server: globe with meridians."""
    cx, cy = 128, 128
    d2 = ImageDraw.Draw(draw._image)
    # Shadow
    shadow = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow)
    sd.ellipse([cx - 93, cy - 93, cx + 93, cy + 93], fill=(0, 0, 0, 35))
    shadow = shadow.filter(ImageFilter.GaussianBlur(radius=8))
    draw._image.paste(shadow, (0, 0), shadow)
    # Globe
    d2.ellipse([cx - 90, cy - 90, cx + 90, cy + 90], fill=p["gradient1"], outline=p["dark"], width=3)
    d2.ellipse([cx - 40, cy - 90, cx + 40, cy + 90], outline=p["accent"], width=2)
    d2.line([(cx, cy - 90), (cx, cy + 90)], fill=p["accent"], width=2)
    d2.line([(cx - 90, cy), (cx + 90, cy)], fill=p["accent"], width=2)
    d2.arc([cx - 70, cy - 70, cx + 70, cy + 70], 0, 180, fill=p["accent"], width=2)
    d2.arc([cx - 70, cy - 70, cx + 70, cy + 70], 180, 360, fill=p["accent"], width=2)


def _draw_mail_server(draw, p):
    """Mail server: envelope with flap."""
    body = [PAD + 10, 55, SIZE - PAD - 10, 200]
    _rounded_rect_with_shadow(draw._image, body, 10, p["gradient1"])
    d2 = ImageDraw.Draw(draw._image)
    # Flap
    d2.polygon([(PAD + 10, 55), (128, 130), (SIZE - PAD - 10, 55)], fill=p["dark"])
    d2.line([(PAD + 10, 55), (128, 130)], fill=p["accent"], width=3)
    d2.line([(SIZE - PAD - 10, 55), (128, 130)], fill=p["accent"], width=3)
    # Stamp
    d2.rectangle([175, 65, 210, 100], fill=p["accent"], outline=p["secondary"], width=2)
    d2.rectangle([180, 70, 205, 95], outline=p["primary"], width=2)


def _draw_folder(draw, p):
    """Folder: folder shape with tab and label area."""
    # Tab
    d2 = ImageDraw.Draw(draw._image)
    d2.rounded_rectangle([PAD + 10, 35, 110, 65], radius=6, fill=p["gradient1"], outline=p["dark"], width=2)
    # Main body
    body = [PAD + 10, 55, SIZE - PAD - 10, 210]
    _rounded_rect_with_shadow(draw._image, body, 8, p["gradient1"])
    d2 = ImageDraw.Draw(draw._image)
    # Label area
    d2.rounded_rectangle([50, 90, 206, 175], radius=6, fill=p["accent"], outline=p["secondary"], width=1)
    for y in (110, 130, 150):
        d2.line([(70, y), (186, y)], fill=p["primary"], width=3)


# ── Icon dispatch ──────────────────────────────────────────────
SHAPE_DRAWERS = {
    "Router": _draw_router,
    "Switch": _draw_switch,
    "Firewall": _draw_firewall,
    "Server": _draw_server,
    "Workstation": _draw_workstation,
    "Laptop": _draw_laptop,
    "Printer": _draw_printer,
    "Generic": _draw_generic,
    "Network": _draw_network,
    "Communication": _draw_communication,
    "Satellite": _draw_satellite,
    "InternetServer": _draw_internet_server,
    "MailServer": _draw_mail_server,
    "Folder": _draw_folder,
}


def generate_icon_set(palette, brand_name, output_dir):
    os.makedirs(output_dir, exist_ok=True)
    count = 0
    for name, drawer in SHAPE_DRAWERS.items():
        img = _new_canvas()
        draw = ImageDraw.Draw(img)
        drawer(draw, palette)
        path = os.path.join(output_dir, name + ".png")
        img.save(path, "PNG")
        count += 1
    print(f"  {brand_name}: {count} icons generated")


if __name__ == "__main__":
    base = r"D:\aicode\FPingerSharp\modern-icons"
    print("Generating Huawei icon set (v2)...")
    generate_icon_set(HUAWEI, "Huawei", os.path.join(base, "Huawei"))
    print("Generating H3C icon set (v2)...")
    generate_icon_set(H3C, "H3C", os.path.join(base, "H3C"))
    print("Done!")
