# VoiceRinse

Restore speech in a recording, a YouTube video or a playlist.
Sidon runs locally on the CPU through ONNX Runtime. No GPU or Python installation is required.

## Try a preview

Extract the package for your system and keep the native libraries beside
the executable. Add `ffmpeg` and `ffprobe` to your `PATH`.

```sh
./voicerinse interview.wav --preview
```

Listen to the first 30 seconds in `restored/interview.sidon.preview.wav`.
On Windows, run `.\voicerinse.exe` in PowerShell.

The first run downloads about 391 MiB of model files and verifies their
SHA-256 checksums. The default cache is `~/.local/share/voicerinse/sidon-v0.1`
on Linux and `%LOCALAPPDATA%\voicerinse\sidon-v0.1` on Windows.

## Restore a recording

```sh
./voicerinse interview.wav
./voicerinse lesson.mp4 --threads 4 -o lessons
```

VoiceRinse leaves the source untouched. Audio files become 24-bit mono WAV
files at 48 kHz. For video, VoiceRinse copies the picture into an MP4 file
and replaces the audio with 48 kHz mono AAC. The video codec must work in MP4.

VoiceRinse uses the first audio track and the first video track that is not
cover art. It omits subtitles, extra tracks and chapters. FFmpeg normalizes
the speech to a target of −18 LUFS and limits peaks. Listen for changes to
names and quiet words before sharing a restored recording.

## Process a playlist

For YouTube links, install
[yt-dlp](https://github.com/yt-dlp/yt-dlp#installation) with
[JavaScript support](https://github.com/yt-dlp/yt-dlp/wiki/EJS)
and add Node.js or Deno to your `PATH`.
Only use material you have permission to download and edit.

Set `PLAYLIST_URL` to the playlist link. Review the queue before downloading.

```sh
./voicerinse "$PLAYLIST_URL" --list
./voicerinse "$PLAYLIST_URL" -o lessons
```

VoiceRinse processes one item at a time and keeps the model loaded.
Run the same command again to skip completed files and restart an
interrupted item. A change in the title or playlist order may change
the output name.

## Options

| Option | Effect |
| --- | --- |
| `-o, --output DIR` | Save files in this directory. The default is `./restored`. |
| `--single` | Process just the linked video when the URL also includes a playlist. |
| `--list` | Show the queue without downloading media or model files. |
| `--preview` | Restore up to 30 seconds per item. Remote videos still download in full. |
| `--threads N` | Set the CPU thread count. The default is the smaller of 6 and the logical CPU count. |
| `--models DIR` | Read and cache the selected model files directly in this directory. |
| `--force` | Replace existing output only after the new export passes validation. |

VoiceRinse writes output paths to stdout and progress to stderr. It exits
with 0 on success, 1 on failure, 2 for invalid arguments or 130 on Ctrl+C.

## Model

[Sidon v0.1](https://huggingface.co/sarulab-speech/sidon-v0.1) uses an
[ONNX export](https://huggingface.co/OpenVoiceOS-Model-Exports/sidon/tree/289a72a48d9e39c4efc3cf79fb3cd05178090292)
with an INT8 feature extractor and an FP32 decoder. It processes 16 kHz
audio in 14-second blocks and produces 48 kHz audio. Each block includes up to
a second of context on either side. Adjacent blocks blend over 100 ms.

## Build and test

Install Git and [mise](https://mise.jdx.dev/getting-started.html).
Install the [.NET Native AOT build tools](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/)
on the target system. Ubuntu needs `clang` and `zlib1g-dev`. On Windows, install
the **Desktop development with C++** workload in Visual Studio.

From the root of a trusted clone, install the pinned tools and run the checks.

```sh
mise trust
mise install
mise run quality
mise run publish
mise exec -- ./dist/voicerinse --help
```

The `quality` task checks formatting, workflows, secrets and .NET diagnostics,
then runs the Release tests. ReSharper runs through Bash and NuGet.
Use `mise run test` for the tests alone. They generate local media and
do not download model weights.

The project pins the .NET SDK, FFmpeg, yt-dlp, Node.js and the quality tools.
Use `mise exec --` to run the CLI with these tools on your `PATH`.

```sh
mise exec -- ./dist/voicerinse interview.wav --preview
```

GitHub Actions runs the tests on Linux and builds x64 Native AOT packages
for Linux and Windows.
