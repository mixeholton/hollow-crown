"""Makes every sound of the game: python art/sound/make.py [name ... | start*] (docs/THEME.md §6). Effects as WAV, the music as
Ogg Vorbis (needs ffmpeg), into the game's Resources. The same script makes the same sounds."""
import multiprocessing
import pathlib
import subprocess
import sys
import tempfile

import attacks  # noqa: F401, it adds to effects.SOUNDS
import effects
import music
import voices  # noqa: F401, it adds to effects.SOUNDS too
from instruments import SR, band, chance, finish, loudness, room, save

OUT = pathlib.Path(__file__).resolve().parents[2] / "unity/Assets/HollowCrown/Resources/Sound"


def effect(job):
    name, variant = job
    recipe, variants, loud, wet, hall = effects.SOUNDS[name]
    x = finish(room(recipe(chance(f"{name} {variant}")), hall, wet), loud)
    # A voice has nothing above 10 kHz: half the samples do.
    where = OUT / f"{name}{f'_{variant + 1}' if variants > 1 else ''}.wav"
    if name.startswith("voice."):
        save(where, band(x, 30, 9000, 6)[::2], SR // 2)
    else:
        save(where, x)
    return name, variant, len(x) / SR, loudness(x), float(abs(x).max())


def layer(name):
    x = music.LAYERS[name](chance(name))
    with tempfile.TemporaryDirectory() as folder:
        save(f"{folder}/x.wav", x)
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", f"{folder}/x.wav", "-c:a", "libvorbis", "-q:a", "4",
                        "-fflags", "+bitexact", "-flags:a", "+bitexact", str(OUT / f"music.{name}.ogg")], check=True)
    return name, 0, x.shape[1] / SR, loudness(x.mean(axis=0)), float(abs(x).max())


def main():
    asked = set(sys.argv[1:])
    OUT.mkdir(parents=True, exist_ok=True)
    jobs = [(n, v) for n, s in effects.SOUNDS.items() for v in range(s[1]) if not asked or n in asked or n.startswith(tuple(a[:-1] for a in asked if a.endswith("*")))]
    layers = [n for n in music.LAYERS if not asked or f"music.{n}" in asked]
    with multiprocessing.Pool(6) as pool:
        slow = pool.map_async(layer, layers, 1)
        for name, variant, seconds, loud, peak in pool.map(effect, jobs) + slow.get():
            print(f"{name:28} {variant + 1}  {seconds:5.2f} s  {loud:6.1f} dB  peak {peak:.2f}")


if __name__ == "__main__":
    main()
