"""Gathers the licences of what the game carries that others made into licences/, word for word from their own files.

  python tools/licences.py "C:/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor"

Run it again after an upgrade of Unity or of a package (LicencesTests fails until then), with the project opened by that
Unity once, so that unity/Library/PackageCache is its own. Each file is a name, what it does in the game, what its
licence is called, an empty line and the text. The game shows them (Start page > Credits) and has the folder beside it.

How the list was found: the packages in unity/Packages/manifest.json that ship, the third-party notices those come with,
the names in their shaders, and the libraries Unity compiles into GameAssembly.dll (unity/Library/Bee/*.dag.json names
their sources). What is inside UnityPlayer.dll is Unity's own to answer for; it comes with no list.
"""
import glob
import json
import os
import re
import sys
import textwrap

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WIDEST = 100  # an address may be longer: CreditsPage.Widest has room for it


def read(path):
    with open(path, encoding="utf-8-sig") as file:
        return file.read().replace("\r\n", "\n")


def between(text, first, last):
    """From the line that has `first` to the next one that has `last`, both with it."""
    lines = text.split("\n")
    start = next(i for i, line in enumerate(lines) if first in line)
    end = next(i for i in range(start, len(lines)) if last in lines[i])
    return "\n".join(lines[start:end + 1])


def bare(comment):
    """A comment's words without its slashes and stars."""
    return "\n".join(re.sub(r"^\s*(//|/\*\*?|\*/|\*)? ?", "", line).rstrip().removesuffix("*/") for line in comment.split("\n"))


def fold(text):
    lines = []
    for line in textwrap.dedent(text).expandtabs(4).split("\n"):
        line = line.rstrip()
        indent = line[:len(line) - len(line.lstrip())]
        lines += textwrap.wrap(line, WIDEST, subsequent_indent=indent, break_long_words=False, break_on_hyphens=False) or [""]
    folded = "\n".join(lines).strip("\n")
    return re.sub(r"\n{3,}", "\n\n", folded) + "\n"


def main(editor):
    def package(name):
        found = glob.glob(os.path.join(ROOT, "unity/Library/PackageCache", name + "@*"))
        assert len(found) == 1, (name, found)
        return found[0]

    core, universal = package("com.unity.render-pipelines.core"), package("com.unity.render-pipelines.universal")
    il2cpp = os.path.join(editor, "Data/il2cpp")
    dotnet = read(os.path.join(editor, "Data/DotNetSdk/ThirdPartyNotices.txt"))
    version = re.search(r"m_EditorVersion: (\S+)", read(os.path.join(ROOT, "unity/ProjectSettings/ProjectVersion.txt"))).group(1)
    assert version in editor, f"the project is made with Unity {version}"
    manifest = json.loads(read(os.path.join(ROOT, "unity/Packages/manifest.json")))["dependencies"]
    ships = [f"{name} {of}" for name, of in manifest.items()
             if name.startswith("com.unity.") and not re.match(r"com\.unity\.(ide\.|modules\.|test-framework)", name)]

    def notice(name):
        """One part of the list of notices that comes with .NET, without its heading."""
        part = dotnet[dotnet.index("License notice for " + name + "\n"):].split("\n", 2)[2]
        return re.split(r"\n(?:License notice for|Third party notice for) ", part)[0]

    ffx = os.path.join(core, "Runtime/PostProcessing/Shaders/ffx")
    pieces = [
        ("Alegreya Sans", "The letters, with other digits and a name of their own", "SIL Open Font License 1.1",
         read(os.path.join(ROOT, "unity/Assets/HollowCrown/Fonts/OFL.txt"))),
        ("LiteNetLib", "Carries the match between the players and the server", "MIT License",
         read(os.path.join(ROOT, "unity/Packages/com.revenantx.litenetlib/LICENSE.md"))),
        ("Unity", "The engine the game runs on", "Unity's terms; its packages: Unity Companion License",
         f"Made with Unity {version}.\nPackages: {', '.join(ships)}, and those they need.\n\n" + read(os.path.join(universal, "LICENSE.md"))
         + "\n\nThe libraries of DirectX 12, DirectStorage and Visual C++ beside the game are Microsoft's, and put there by Unity.\n"),
        (".NET and Mono", "The language the game is written in, and its library", "MIT License",
         read(os.path.join(editor, "Data/DotNetSdk/LICENSE.txt")) + "\n\n" + notice("Mono") + "\n\n" + notice("Xamarin and Novell")),
        ("Boehm collector", "Clears away memory no longer used", "A permissive licence of its own",
         between(read(os.path.join(il2cpp, "external/bdwgc/README.md")), "Copyright (c) 1988, 1989", "included in its entirety")),
        ("ICU and Unicode data", "Knows the world's letters", "Unicode License", notice("Unicode data")),
        ("zlib", "Packs and unpacks", "zlib License",
         between(read(os.path.join(il2cpp, "external/zlib-unity/README")), "Copyright notice:", "madler@alumni")),
        ("Brotli", "Packs and unpacks", "MIT License", notice("Brotli")),
        ("xxHash", "Finds things fast", "BSD 2-Clause License",
         between(read(os.path.join(il2cpp, "external/xxHash/xxhash.h")), "xxHash - Extremely", "source repository")),
        ("sparsehash", "Finds things fast", "BSD 3-Clause License",
         bare(between(read(os.path.join(il2cpp, "external/google/sparsehash/dense_hash_map.h")), "Copyright", "POSSIBILITY OF SUCH DAMAGE"))),
        ("AMD FidelityFX", "Sharpens the picture", "MIT License",
         "FidelityFX Super Resolution, and Unity's Spatial Temporal Post-Processing, which is built on it:\n\n"
         + bare(between(read(os.path.join(ffx, "ffx_fsr1.hlsl")), "Copyright (c)", "THE SOFTWARE."))
         + "\n\nFloat approximations:\n\n" + bare(between(read(os.path.join(ffx, "ffx_a.hlsl")), "Copyright (c) 2014 Michal", "DEALINGS IN THE"))
         + "\n\nContrast adaptive sharpening and luma preserving mapping:\n\n"
         + bare(between(read(os.path.join(ffx, "ffx_cas.hlsl")), "Copyright (c)", "DEALINGS IN THE"))),
        ("FXAA", "Smooths edges", "NVIDIA's BSD licence",
         read(os.path.join(universal, "Third Party Notices.md")).split("---------\n", 1)[1]),
        ("ACES", "Turns light into the colours of film", "A.M.P.A.S. licence",
         bare(between(read(os.path.join(core, "ShaderLibrary/ACES.hlsl")), "Academy Color Encoding System (ACES) software", "UNDISCLOSED."))),
        ("Unity's ray tracing", "RadeonRays, Bullet and a Sobol sampler; carried, not used", "MIT and zlib Licenses",
         read(os.path.join(core, "THIRD PARTY NOTICES.md")).split("---------\n", 1)[1]),
        ("Other parts of the renderer", "Edges, blur and outlines", "MIT and Boost Licenses",
         "SMAA:\n\n" + bare(between(read(os.path.join(universal, "Shaders/PostProcessing/SubpixelMorphologicalAntialiasing.hlsl")), "Copyright (C)", "* SOFTWARE."))
         + "\n\nCoverage:\n\n" + between(read(os.path.join(core, "ShaderLibrary/Coverage.hlsl")), "Copyright (c)", "SOFTWARE.")
         + "\n\nMiniEngine:\n\n" + bare(between(read(os.path.join(universal, "Runtime/MipGen/Shaders/ColorPyramid.compute")), "This is a modified version", "Author:"))
         + "\n\nClipper:\n\n" + re.sub(r"(?m)^\*(.*?)\s*\*?$", r"\1", between(read(os.path.join(universal, "Runtime/2D/Clipper.cs")), "* Author ", "LICENSE_1_0.txt"))),
    ]
    folder = os.path.join(ROOT, "licences")
    os.makedirs(folder, exist_ok=True)
    for old in glob.glob(os.path.join(folder, "*.txt")):
        os.remove(old)
    for i, (name, does, licence, text) in enumerate(pieces, 1):
        slug = re.sub(r"[^a-z0-9]+", "-", name.lower()).strip("-")
        body = fold(text)
        with open(os.path.join(folder, f"{i:02}-{slug}.txt"), "w", encoding="utf-8", newline="\n") as file:
            file.write(f"{name}\n{does}\n{licence}\n\n{body}")
        print(f"{i:02}-{slug}.txt", body.count("\n"), "lines")


if __name__ == "__main__":
    main(sys.argv[1])
