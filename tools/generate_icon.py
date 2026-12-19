"""Generate a simple 32x32 microphone icon (ICO) without external dependencies."""
import struct
import sys

W = H = 32

# RGBA canvas, origin top-left. RGB tuples are (r, g, b, a).
px = [[(0, 0, 0, 0) for _ in range(W)] for _ in range(H)]


def blend(x, y, color, alpha=255):
    if 0 <= x < W and 0 <= y < H:
        r, g, b, _ = px[y][x]
        if alpha >= 255:
            px[y][x] = (color[0], color[1], color[2], 255)
        else:
            px[y][x] = (
                int(r * (1 - alpha / 255) + color[0] * alpha / 255),
                int(g * (1 - alpha / 255) + color[1] * alpha / 255),
                int(b * (1 - alpha / 255) + color[2] * alpha / 255),
                255,
            )


BLUE = (37, 99, 235)
WHITE = (245, 248, 255)
LIGHT = (147, 197, 253)

# Rounded-square background
radius = 7
for y in range(H):
    for x in range(W):
        cx = min(max(x, radius), W - 1 - radius)
        cy = min(max(y, radius), H - 1 - radius)
        if (x - cx) ** 2 + (y - cy) ** 2 <= radius ** 2:
            blend(x, y, BLUE)

# Microphone capsule (rounded rect)
for y in range(6, 19):
    for x in range(12, 21):
        rx = min(max(x, 14), 18)
        ry = min(max(y, 8), 16)
        if (x - rx) ** 2 + (y - ry) ** 2 <= 4:
            blend(x, y, WHITE)

# Mic cradle / stand
for x in range(9, 24):
    for y in range(19, 22):
        cx = min(max(x, 12), 20)
        if abs(x - cx) <= 0 or (x - cx) ** 2 + (y - 19) ** 2 <= 9:
            blend(x, y, WHITE)
for y in range(22, 26):
    blend(16, y, WHITE)
for x in range(12, 21):
    blend(x, 26, LIGHT)

# Build ICO: BMP (BITMAPINFOHEADER + BGRA bottom-up + AND mask)
and_mask = bytes((W + 31) // 32 * 4 * H)  # fully opaque mask
pixels = bytearray()
for y in range(H - 1, -1, -1):
    for x in range(W):
        r, g, b, a = px[y][x]
        pixels += bytes((b, g, r, a))

header = struct.pack(
    "<IiiHHIIiiII", 40, W, H * 2, 1, 32, 0, len(pixels), 0, 0, 0, 0
)
image = header + bytes(pixels) + and_mask

ico = struct.pack("<HHH", 0, 1, 1)
ico += struct.pack(
    "<BBBBHHII", W, H, 0, 0, 1, 32, len(image), 6 + 16
)
ico += image

out = sys.argv[1] if len(sys.argv) > 1 else "MicBoost.ico"
with open(out, "wb") as f:
    f.write(ico)
print("wrote", out, len(ico), "bytes")
