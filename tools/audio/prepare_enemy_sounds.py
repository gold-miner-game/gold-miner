"""Prepare the six supplied MP3s for frame-aligned gameplay (requires ffmpeg).

Usage: python tools/audio/prepare_enemy_sounds.py <source-directory>
Originals are preserved. Runtime WAVs avoid MP3 decoder padding on short effects.
"""
import argparse
import array
import math
from pathlib import Path
import subprocess
import tempfile
import wave

# Source start/end in seconds, target mono peak in dBFS, final duration when stretched.
SETTINGS = {
    "launcher_fire": (0.060, 0.320, -3, None),
    "missile_whistle": (0.000, 1.000, -7, 1.2),
    # missile_boom: replaced by the sound director's takes missile_boom_1..3 (a deeper thump, louder)
    "builder_cast": (0.000, 0.740, -6, None),
    "wall_rise": (0.320, 0.610, -4, None),
    "wall_crumble": (0.150, 0.680, -6, None),
}


def prepare(source: Path, destination: Path):
    with tempfile.TemporaryDirectory() as temporary:
        # Only the original take of each cue (<cue>.wav) is written; extra takes (<cue>_2.wav ...) are left alone.
        for cue, (start, end, peak_db, duration) in SETTINGS.items():
            decoded = Path(temporary) / (cue + ".wav")
            subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(source / (cue + ".mp3")),
                            "-ac", "1", "-ar", "44100", "-c:a", "pcm_s16le", str(decoded)], check=True)
            with wave.open(str(decoded)) as audio:
                rate = audio.getframerate()
                values = array.array("h", audio.readframes(audio.getnframes()))
            selected = values[round(start * rate):round(end * rate)]
            gain = 10 ** (peak_db / 20) * 32767 / max(abs(v) for v in selected)
            filters = [f"atrim=start={start}:end={end}", "asetpts=PTS-STARTPTS", f"volume={gain}"]
            if duration:
                filters += [f"atempo={(end-start)/duration}", "apad", f"atrim=duration={duration}"]
            length = duration or end - start
            filters += ["afade=t=in:d=0.003", f"afade=t=out:st={length-0.02}:d=0.02"]
            target = destination / cue / (cue + ".wav")
            target.parent.mkdir(parents=True, exist_ok=True)
            subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(decoded), "-af", ",".join(filters),
                            "-c:a", "pcm_s16le", str(target)], check=True)
            print(f"{cue}: trim {start:.3f}..{end:.3f}s, gain {20*math.log10(gain):+.1f}dB, duration {length:.3f}s")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("--destination", type=Path, default=Path(__file__).resolve().parents[2] / "Assets/Resources/Audio/Sfx")
    args = parser.parse_args()
    prepare(args.source, args.destination)
