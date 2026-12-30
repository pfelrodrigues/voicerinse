# ![Waveform](.github/mark.svg) VoiceRinse

[![CI](https://github.com/pfelrodrigues/voicerinse/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/pfelrodrigues/voicerinse/actions/workflows/ci.yml)
[CLI guide](docs/guide.md) · [.NET library](src/VoiceRinse.Audio/README.md) · [Apache 2.0](LICENSE)

Restore speech in a recording, a video, or a YouTube playlist.
VoiceRinse processes audio locally and keeps your original files intact.
Sidon and VoiceFixer run on the CPU. On Windows, Sidon can also use your GPU.

## Try a 30-second preview

With Git and [mise](https://mise.jdx.dev/getting-started.html) installed,
run these commands on Linux or Windows x64. Replace `interview.wav` with
the path to your recording.

```sh
git clone https://github.com/pfelrodrigues/voicerinse.git
cd voicerinse
mise trust
mise install
mise run cli -- interview.wav --preview
```

The first run downloads Sidon (391 MiB). Listen to
`restored/interview.sidon.preview.wav`, then drop `--preview` to restore
the full recording.

## Common tasks

| Task | Run from the project directory |
| --- | --- |
| Restore a video and keep the picture | `mise run cli -- lecture.mp4` |
| Preview with VoiceFixer | `mise run cli -- interview.wav --preview --model voicefixer` |
| Save the result in another folder | `mise run cli -- interview.wav -o clean` |
| See all options | `mise run cli -- --help` |

VoiceRinse saves audio as 48 kHz mono WAV and video as MP4 with a
new audio track. Check names and quiet words before sharing the result.

Prefer a standalone executable? [Download a build](docs/guide.md#install-the-cli) or [compile the CLI](docs/guide.md#build-and-test).
See the [playlist guide](docs/guide.md#process-a-playlist) to queue videos
and resume interrupted work.

## License

VoiceRinse uses the [Apache License 2.0](LICENSE). The model weights are
separate downloads with [their own licenses](THIRD-PARTY-NOTICES.md).
