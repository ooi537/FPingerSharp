#!/usr/bin/env python3
"""Generate Huawei and H3C network device icon sets (256x256 RGBA PNG)."""
import os
from PIL import Image, ImageDraw, ImageFont

SIZE = 256

# ── Color palettes ──────────────────────────────────────────────
HUAWEI = {
    "primary":   (206, 17, 38),     # Huawei red
    "secondary": (30, 30, 30),      # dark gray
    "accent":    (255, 255, 255),   # white
    "light":     (250, 240, 240),   # very light red tint
    "dark":      (120, 10, 20),     # darker red
}

H3C = {
    "primary":   (0, 102, 204),     # H3C blue
    "secondary": (30, 30, 30),
    "accent":    (255, 255, 255),
    "light":     (235, 242, 252),
    "dark":      (0, 60, 130),
}


def _rounded_rect(draw, xy, radius, fill=None, outline=None, width=1):
    draw.rounded_rectangle(xy, radius=radius, fill=fill, outline=outline, width=width)


def _new_canvas(bg=(0, 0, 0, 0)):
    return Image.new("RGBA", (SIZE, SIZE), bg)


def _draw_base(draw, palette, shape_type):
    """Draw a common base shape depending on device type."""
    p = palette
    if shape_type == "router":
        # Rounded rectangle body
        _rounded_rect(draw, [30, 70, 226, 186], 18, fill=p["primary"])
        _rounded_rect(draw, [30, 70, 226, 186], 18, outline=p["dark"], width=3)
        # Antenna lines on top
        for x in (70, 128, 186):
            draw.line([(x, 70), (x, 30)], fill=p["secondary"], width=4)
            draw.ellipse([x - 8, 14, x + 8, 30], fill=p["secondary"])
        # LED dots
        for i, x in enumerate(range(60, 200, 30)):
            color = p["accent"] if i % 2 == 0 else p["dark"]
            draw.ellipse([x - 5, 100, x + 5, 110], fill=color)
        # Ports row
        for x in range(60, 200, 25):
            draw.rectangle([x, 140, x + 15, 160], fill=p["accent"], outline=p["secondary"], width=1)
        # Label strip
        draw.rectangle([30, 170, 226, 186], fill=p["secondary"])

    elif shape_type == "switch":
        # Wide flat rectangle
        _rounded_rect(draw, [20, 80, 236, 176], 14, fill=p["primary"])
        _rounded_rect(draw, [20, 80, 236, 176], 14, outline=p["dark"], width=3)
        # Port grid (2 rows x 8 cols)
        for row in range(2):
            for col in range(8):
                x = 40 + col * 24
                y = 100 + row * 32
                draw.rectangle([x, y, x + 16, y + 20], fill=p["accent"], outline=p["secondary"], width=1)
        # LED strip
        for i in range(8):
            x = 40 + i * 24 + 4
            draw.ellipse([x, 86, x + 8, 94], fill=p["accent"])
        # Label
        draw.rectangle([20, 162, 236, 176], fill=p["secondary"])

    elif shape_type == "firewall":
        # Brick wall pattern
        _rounded_rect(draw, [30, 40, 226, 216], 10, fill=p["primary"])
        _rounded_rect(draw, [30, 40, 226, 216], 10, outline=p["dark"], width=3)
        # Brick lines
        for row in range(6):
            y = 50 + row * 28
            offset = 20 if row % 2 == 0 else 0
            for col in range(-1, 5):
                x = 30 + col * 40 + offset
                draw.line([(x, y), (x + 40, y)], fill=p["dark"], width=2)
            draw.line([(30, y), (226, y)], fill=p["dark"], width=2)
        # Padlock in center
        draw.rounded_rectangle([100, 100, 156, 160], radius=8, fill=p["accent"], outline=p["secondary"], width=2)
        draw.arc([108, 80, 148, 120], 180, 360, fill=p["secondary"], width=4)
        draw.ellipse([120, 120, 136, 136], fill=p["secondary"])

    elif shape_type == "ap":
        # Dome shape
        draw.ellipse([50, 140, 206, 256], fill=p["primary"])
        draw.ellipse([50, 140, 206, 256], outline=p["dark"], width=3)
        # Antenna
        draw.line([(128, 140), (128, 50)], fill=p["secondary"], width=5)
        draw.ellipse([116, 30, 140, 54], fill=p["secondary"])
        # Signal waves
        for r in (30, 50, 70):
            draw.arc([128 - r, 20, 128 + r, 100], 200, 340, fill=p["primary"], width=3)
        # Base
        _rounded_rect(draw, [80, 200, 176, 240], 6, fill=p["secondary"])

    elif shape_type == "ac":
        # Box with wave pattern
        _rounded_rect(draw, [30, 40, 226, 216], 14, fill=p["primary"])
        _rounded_rect(draw, [30, 40, 226, 216], 14, outline=p["dark"], width=3)
        # Wave lines
        for i in range(3):
            y = 70 + i * 40
            points = []
            for x in range(40, 220, 4):
                points.append((x, y + 10 * ((x // 20) % 2)))
            draw.line(points, fill=p["accent"], width=3)
        # LED
        draw.ellipse([110, 180, 146, 216], fill=p["accent"], outline=p["secondary"], width=2)

    elif shape_type == "server":
        # Server rack (3 units)
        for i in range(3):
            y = 30 + i * 70
            _rounded_rect(draw, [30, y, 226, y + 60], 8, fill=p["primary"])
            _rounded_rect(draw, [30, y, 226, y + 60], 8, outline=p["dark"], width=2)
            # LED row
            for j, x in enumerate(range(50, 120, 20)):
                color = p["accent"] if j < 2 else p["dark"]
                draw.ellipse([x, y + 20, x + 10, y + 30], fill=color)
            # Vent slots
            for x in range(140, 210, 12):
                draw.line([(x, y + 15), (x, y + 45)], fill=p["secondary"], width=2)

    elif shape_type == "workstation":
        # Monitor + base
        _rounded_rect(draw, [30, 30, 226, 180], 10, fill=p["primary"])
        _rounded_rect(draw, [30, 30, 226, 180], 10, outline=p["dark"], width=3)
        # Screen area
        _rounded_rect(draw, [44, 44, 212, 166], 6, fill=p["accent"])
        # Screen content (lines)
        for i, y in enumerate(range(60, 150, 18)):
            w = 80 + (i * 30) % 100
            draw.line([(60, y), (60 + w, y)], fill=p["primary"], width=3)
        # Stand
        draw.rectangle([110, 180, 146, 210], fill=p["secondary"])
        _rounded_rect(draw, [70, 210, 186, 230], 6, fill=p["secondary"])

    elif shape_type == "laptop":
        # Screen
        _rounded_rect(draw, [40, 30, 216, 170], 8, fill=p["primary"])
        _rounded_rect(draw, [40, 30, 216, 170], 8, outline=p["dark"], width=3)
        _rounded_rect(draw, [54, 44, 202, 156], 4, fill=p["accent"])
        # Keyboard base
        _rounded_rect(draw, [20, 170, 236, 210], 10, fill=p["secondary"])
        _rounded_rect(draw, [20, 170, 236, 210], 10, outline=p["dark"], width=2)
        # Key dots
        for row in range(2):
            for col in range(8):
                x = 36 + col * 24
                y = 180 + row * 16
                draw.rectangle([x, y, x + 18, y + 10], fill=p["primary"], outline=p["dark"], width=1)

    elif shape_type == "printer":
        # Top paper output
        draw.rectangle([60, 20, 196, 50], fill=p["accent"], outline=p["secondary"], width=2)
        draw.rectangle([70, 30, 186, 45], fill=p["light"], outline=p["secondary"], width=1)
        # Main body
        _rounded_rect(draw, [30, 50, 226, 200], 12, fill=p["primary"])
        _rounded_rect(draw, [30, 50, 226, 200], 12, outline=p["dark"], width=3)
        # Control panel
        _rounded_rect(draw, [40, 70, 120, 110], 6, fill=p["secondary"])
        draw.ellipse([50, 80, 70, 100], fill=p["accent"])
        draw.ellipse([80, 80, 100, 100], fill=p["dark"])
        # Paper tray
        _rounded_rect(draw, [50, 150, 206, 190], 6, fill=p["secondary"], outline=p["dark"], width=2)
        draw.rectangle([70, 160, 186, 180], fill=p["accent"])

    elif shape_type == "generic":
        # Hexagonal device
        cx, cy = 128, 128
        r = 90
        points = []
        for i in range(6):
            import math
            angle = math.pi / 3 * i - math.pi / 2
            points.append((cx + r * math.cos(angle), cy + r * math.sin(angle)))
        draw.polygon(points, fill=p["primary"], outline=p["dark"])
        # Inner circle
        draw.ellipse([cx - 30, cy - 30, cx + 30, cy + 30], fill=p["accent"], outline=p["secondary"], width=2)
        # Question mark or dot
        draw.ellipse([cx - 10, cy - 10, cx + 10, cy + 10], fill=p["secondary"])

    elif shape_type == "network":
        # Cloud shape
        cx, cy = 128, 120
        # Build cloud from overlapping circles
        circles = [
            (cx - 50, cy + 20, 45),
            (cx - 20, cy - 10, 50),
            (cx + 20, cy - 5, 48),
            (cx + 50, cy + 20, 42),
            (cx, cy + 30, 55),
        ]
        for x, y, r in circles:
            draw.ellipse([x - r, y - r, x + r, y + r], fill=p["primary"], outline=p["dark"], width=2)
        # Network nodes inside
        for x, y in [(cx - 30, cy + 10), (cx + 30, cy + 10), (cx, cy - 20)]:
            draw.ellipse([x - 8, y - 8, x + 8, y + 8], fill=p["accent"], outline=p["secondary"], width=2)
        draw.line([(cx - 30, cy + 10), (cx + 30, cy + 10)], fill=p["accent"], width=3)
        draw.line([(cx, cy - 20), (cx - 30, cy + 10)], fill=p["accent"], width=3)
        draw.line([(cx, cy - 20), (cx + 30, cy + 10)], fill=p["accent"], width=3)

    elif shape_type == "communication":
        # Antenna tower
        draw.line([(128, 220), (128, 40)], fill=p["secondary"], width=6)
        # Cross bars
        for y in (60, 100, 140):
            w = 40 + (220 - y) // 4
            draw.line([(128 - w, y), (128 + w, y)], fill=p["primary"], width=4)
        # Signal waves
        for r in (30, 55, 80):
            draw.arc([128 - r, 10, 128 + r, 90], 200, 340, fill=p["primary"], width=3)
        # Base
        _rounded_rect(draw, [80, 210, 176, 240], 6, fill=p["secondary"])

    elif shape_type == "satellite":
        # Dish
        draw.ellipse([40, 40, 216, 200], fill=p["primary"], outline=p["dark"], width=3)
        draw.ellipse([70, 70, 186, 170], fill=p["accent"], outline=p["secondary"], width=2)
        # Signal dot
        draw.ellipse([110, 110, 146, 146], fill=p["primary"])
        # Support
        draw.line([(128, 200), (128, 230)], fill=p["secondary"], width=6)
        _rounded_rect(draw, [90, 230, 166, 250], 6, fill=p["secondary"])

    elif shape_type == "internet_server":
        # Globe
        cx, cy = 128, 128
        draw.ellipse([cx - 90, cy - 90, cx + 90, cy + 90], fill=p["primary"], outline=p["dark"], width=3)
        # Meridians
        draw.ellipse([cx - 40, cy - 90, cx + 40, cy + 90], outline=p["accent"], width=2)
        draw.line([(cx, cy - 90), (cx, cy + 90)], fill=p["accent"], width=2)
        # Equator
        draw.line([(cx - 90, cy), (cx + 90, cy)], fill=p["accent"], width=2)
        # Inner arcs
        draw.arc([cx - 70, cy - 70, cx + 70, cy + 70], 0, 180, fill=p["accent"], width=2)
        draw.arc([cx - 70, cy - 70, cx + 70, cy + 70], 180, 360, fill=p["accent"], width=2)

    elif shape_type == "mail_server":
        # Envelope
        _rounded_rect(draw, [30, 60, 226, 200], 10, fill=p["primary"], outline=p["dark"], width=3)
        # Flap
        draw.polygon([(30, 60), (128, 130), (226, 60)], fill=p["dark"])
        draw.line([(30, 60), (128, 130)], fill=p["accent"], width=3)
        draw.line([(226, 60), (128, 130)], fill=p["accent"], width=3)
        # Stamp
        draw.rectangle([180, 70, 210, 100], fill=p["accent"], outline=p["secondary"], width=2)
        draw.rectangle([185, 75, 205, 95], outline=p["primary"], width=2)

    elif shape_type == "folder":
        # Folder shape
        _rounded_rect(draw, [30, 50, 226, 210], 8, fill=p["primary"], outline=p["dark"], width=3)
        # Tab
        _rounded_rect(draw, [30, 35, 110, 65], 6, fill=p["primary"], outline=p["dark"], width=3)
        # Label area
        _rounded_rect(draw, [50, 90, 206, 180], 6, fill=p["accent"], outline=p["secondary"], width=1)
        # Lines in label
        for y in (110, 130, 150):
            draw.line([(70, y), (186, y)], fill=p["primary"], width=3)


def generate_icon_set(palette, brand_name, output_dir):
    """Generate all icons for a brand."""
    os.makedirs(output_dir, exist_ok=True)
    shapes = [
        "Router", "Switch", "Firewall", "Server", "Workstation",
        "Laptop", "Printer", "Generic", "Network", "Communication",
        "Satellite", "InternetServer", "MailServer", "Folder",
    ]
    for shape in shapes:
        img = _new_canvas()
        draw = ImageDraw.Draw(img)
        _draw_base(draw, palette, shape.lower())
        path = os.path.join(output_dir, shape + ".png")
        img.save(path, "PNG")
        print(f"  Generated: {path}")
    print(f"{brand_name} icon set: {len(shapes)} icons")


if __name__ == "__main__":
    base = r"D:\aicode\FPingerSharp\modern-icons"
    print("Generating Huawei icon set...")
    generate_icon_set(HUAWEI, "Huawei", os.path.join(base, "Huawei"))
    print("Generating H3C icon set...")
    generate_icon_set(H3C, "H3C", os.path.join(base, "H3C"))
    print("Done!")
