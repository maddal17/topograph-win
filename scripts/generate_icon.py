#!/usr/bin/env python3
"""
Pack PNG icon frames from a provided iconset directory into a multi-resolution
Windows ICO file (16, 32, 48, 64, 128, 256 px PNG-in-ICO).
"""
import os
import struct
import subprocess
import sys
import tempfile


def build_ico(iconset_dir: str, out_ico_path: str) -> None:
    src_1024 = os.path.join(iconset_dir, "icon_512x512@2x.png")
    if not os.path.isfile(src_1024):
        src_1024 = os.path.join(iconset_dir, "icon_512x512.png")
    if not os.path.isfile(src_1024):
        raise FileNotFoundError(f"Iconset PNG not found in {iconset_dir}")

    sizes = [16, 32, 48, 64, 128, 256]
    frames: list[tuple[int, bytes]] = []

    with tempfile.TemporaryDirectory() as tmp:
        for sz in sizes:
            candidate = os.path.join(iconset_dir, f"icon_{sz}x{sz}.png")
            if os.path.isfile(candidate):
                with open(candidate, "rb") as f:
                    frames.append((sz, f.read()))
                continue
            resized = os.path.join(tmp, f"icon_{sz}.png")
            subprocess.run(
                ["sips", "-z", str(sz), str(sz), src_1024, "--out", resized],
                check=True,
                stdout=subprocess.DEVNULL,
                stderr=subprocess.DEVNULL,
            )
            with open(resized, "rb") as f:
                frames.append((sz, f.read()))

    os.makedirs(os.path.dirname(os.path.abspath(out_ico_path)), exist_ok=True)

    # ICONDIR header: reserved(2)=0, type(2)=1 (ICO), count(2)
    header = struct.pack("<HHH", 0, 1, len(frames))
    directory = bytearray()
    payload = bytearray()
    offset = 6 + 16 * len(frames)

    for sz, png_bytes in frames:
        dim = 0 if sz >= 256 else sz
        # bWidth, bHeight, bColorCount, bReserved, wPlanes, wBitCount, dwBytesInRes, dwImageOffset
        directory.extend(struct.pack("<BBBBHHII", dim, dim, 0, 0, 1, 32, len(png_bytes), offset))
        payload.extend(png_bytes)
        offset += len(png_bytes)

    with open(out_ico_path, "wb") as out:
        out.write(header)
        out.write(directory)
        out.write(payload)


if __name__ == "__main__":
    if len(sys.argv) < 2:
        print(
            "Usage: python generate_icon.py <iconset_dir> [output_ico_path]",
            file=sys.stderr,
        )
        sys.exit(1)
    repo_root = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
    default_out = os.path.join(repo_root, "src", "Topograph.App", "Assets", "Topograph.ico")
    iconset = sys.argv[1]
    out_path = sys.argv[2] if len(sys.argv) > 2 else default_out
    build_ico(iconset, out_path)
    print(f"Generated {out_path} ({os.path.getsize(out_path)} bytes)")
