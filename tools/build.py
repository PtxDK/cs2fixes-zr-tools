"""Build ZR Tools locally or on a clean worker with Python 3.10+ and .NET 10."""
import argparse
import hashlib
import io
import os
from pathlib import Path
import shutil
import subprocess
import sys
import urllib.request
import zipfile

ROOT = Path(__file__).resolve().parents[1]
CACHE = ROOT / "obj" / "api-cache"
# Only public reference assemblies. Neither the server nor a GitHub token is needed.
ARCHIVES = [
    (
        "roflmuffin/CounterStrikeSharp/releases/download/v1.0.381/counterstrikesharp-linux-1.0.381.zip",
        "87c13df341639f733790913ff788582c70cd9172ae5bcd03740db1844b4f131f",
        [
            ("CounterStrikeSharpApiPath", "addons/counterstrikesharp/api/CounterStrikeSharp.API.dll",
             "a4e1982d2e130cfdd81c1a9562c016d65b2ce87c71611a7ee3bbd578d1af038e"),
            ("LoggingAbstractionsPath", "addons/counterstrikesharp/api/Microsoft.Extensions.Logging.Abstractions.dll",
             "a76a735b63e6ef3b0bf41ff92423cbd16103b8952e8306140a9bd650346034dc"),
        ],
    ),
    (
        "daffyyyy/CS2-SimpleAdmin/releases/download/build-1.9.1/CS2-SimpleAdmin-1.9.1.zip",
        "f4d4e2304396a2529b5d472f0bf7c42066237b4eaa1fc031bc93eeb11821b0bb",
        [
            ("SimpleAdminApiPath", "counterstrikesharp/shared/CS2-SimpleAdminApi/CS2-SimpleAdminApi.dll",
             "4cfe5a758699f356c66fdaf1c07d3dbe55d3a9b90f1cc3666acb70de9aca262f"),
        ],
    ),
]


def verified(data, expected, name):
    if hashlib.sha256(data).hexdigest() != expected:
        raise ValueError(f"SHA-256 mismatch for {name}")
    return data


def references():
    CACHE.mkdir(parents=True, exist_ok=True)
    for url, digest, entries in ARCHIVES:
        buf = None
        for prop, member, expected in entries:
            path = CACHE / Path(member).name
            if not path.exists() or hashlib.sha256(path.read_bytes()).hexdigest() != expected:
                if buf is None:
                    print("Fetching", url, flush=True)
                    with urllib.request.urlopen("https://github.com/" + url, timeout=90) as response:
                        buf = verified(response.read(), digest, url)
                with zipfile.ZipFile(io.BytesIO(buf)) as archive:
                    path.write_bytes(verified(archive.read(member), expected, member))
            yield f"-p:{prop}={path}"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--fast", action="store_true", help="Compile only, skipping tests and packaging")
    args = parser.parse_args()
    dotnet = os.environ.get("DOTNET_EXE") or shutil.which("dotnet")
    if not dotnet:
        raise SystemExit("Install the .NET 10 SDK or set DOTNET_EXE to the dotnet executable.")
    options = list(references())
    for project in ("ZRTools.csproj", "navigation/ZRToolsNavigation.csproj"):
        subprocess.run([dotnet, "build", project, "-c", "Release", *options], cwd=ROOT, check=True)
    if args.fast:
        return
    subprocess.run([dotnet, "run", "--project", "tests/StateTests.csproj", "-c", "Release"],
                   cwd=ROOT, check=True)
    subprocess.run([sys.executable, "-m", "unittest", "discover", "-s", "tests", "-p", "test_score_trials.py"],
                   cwd=ROOT, check=True)
    subprocess.run([sys.executable, "tools/package-release.py", "--build-dir", "bin/Release/net10.0",
                    "--nav-build-dir", "navigation/bin/Release/net10.0"], cwd=ROOT, check=True)


if __name__ == "__main__":
    main()
