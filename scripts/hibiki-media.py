"""Compare 001 and 002 using the same media fixtures and trusted local Git sources."""
import pathlib, subprocess, sys, tempfile, shutil
root = pathlib.Path(__file__).resolve().parents[1]
mac = sys.platform == "darwin"
refs = ["34e0ed3f700709d07bbf5b1ee5c17348de52c4a0", "HEAD"]
with tempfile.TemporaryDirectory() as work:
    d = pathlib.Path(work)
    if not mac:
        (d/"Scene").mkdir()
        tests = d/"tests/GifPerformance"
        tests.mkdir(parents=True)
        for name in ["Program.cs", "GifPerformance.csproj"]:
            shutil.copy(root/"desktop/tests/GifPerformance"/name, tests/name)
        (d/"tests/fixtures").mkdir()
        shutil.copy(root/"desktop/tests/fixtures/dependent.gif",d/"tests/fixtures")
    for ref in refs:
        source = "macos/Sources/TimedImageView.swift" if mac else "desktop/Scene/ImageFrames.cs"
        path = d/"TimedImageView.swift" if mac else d/"Scene/ImageFrames.cs"
        path.write_bytes(subprocess.check_output(["git","show",ref+":"+source],cwd=root))
        print(ref,flush=True)
        if mac:
            subprocess.run(["xcrun","swiftc","-O",path,root/"macos/tests/TimedImages/main.swift","-o",d/"test"],check=True)
            subprocess.run([d/"test",root/"desktop/tests/fixtures/dependent.gif"],check=True)
        else:
            subprocess.run(["dotnet","build","-c","Release","-v:q"],cwd=tests,check=True)
            for mode in ["--still"]*3+["--release"]:
                subprocess.run(["dotnet",tests/"bin/Release/net10.0/GifPerformance.dll",mode],check=True)
