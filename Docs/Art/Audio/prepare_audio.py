#!/usr/bin/env python3
"""Regenerate every clip under Assets/HelmetHustle/Audio from licensed sources.

Sources (all CC0, see Assets/HelmetHustle/Audio/CREDITS.md):
  - Kenney packs, extracted under $HH_AUDIO_SRC/packs/<pack>/:
      impact-sounds, interface-sounds, rpg-audio, digital-audio, music-jingles
      https://kenney.nl/assets/<pack>
  - OpenGameArt files, placed under $HH_AUDIO_SRC/src/:
      oga_menu_music_awesomeness.wav  https://opengameart.org/content/menu-music
      oga_town_theme.mp3              https://opengameart.org/content/town-theme-rpg
      oga_snowfall_loop.ogg           https://opengameart.org/content/snowfall
      oga_fight.ogg                   https://opengameart.org/content/fast-fight-battle-music
      oga_park_birds.wav              https://opengameart.org/content/park-ambiences
      oga_rainy_night.ogg             https://opengameart.org/content/rain-and-thunders
  - Clips built by the synth_* functions below count as team-made.

Processing: leading silence is trimmed, SFX are downmixed to mono, and every clip
is normalised (two-pass loudnorm, linear=true, TP -1.5; I = -16 sfx / -18 music /
-26 ambience). Clips shorter than 0.5 s are peak-normalised to -3 dBFS instead,
because loudnorm is unreliable on very short material. Output is Ogg Vorbis
(oggenc -q 5); the local ffmpeg build has no libvorbis.

Usage:  HH_AUDIO_SRC=<folder with packs/ and src/> python3 Docs/Art/Audio/prepare_audio.py
Requires: ffmpeg, ffprobe, oggenc (brew install vorbis-tools).
"""
from __future__ import annotations

import json
import math
import os
import random
import struct
import subprocess
import sys
import tempfile
import wave
from pathlib import Path

SRC = Path(os.environ.get("HH_AUDIO_SRC") or sys.exit("Set HH_AUDIO_SRC to the folder holding packs/ and src/ (see the docstring)."))
PACKS = SRC / "packs"
OGA = SRC / "src"
OUT = Path(__file__).resolve().parents[3] / "Assets" / "HelmetHustle" / "Audio"
SR = 44100

LUFS = {"sfx": -16.0, "music": -18.0, "ambience": -26.0}
CHANNELS = {"sfx": 1, "music": 2, "ambience": 2}
LOUDNORM_MIN_SECONDS = 0.5
PEAK_DBFS = -3.0
LEAD_TRIM = "silenceremove=start_periods=1:start_threshold=-50dB:start_silence=0.01"


def pack(name: str, rel: str) -> Path:
    return PACKS / name / rel


def oga_file(name: str) -> Path:
    return OGA / name


# ---------------------------------------------------------------------------
# Team-made synthesis. Each returns mono 16-bit samples at SR; results go
# through the same silence-trim and normalisation as the licensed clips.
# ---------------------------------------------------------------------------

def f32(x: float) -> int:
    return max(-32768, min(32767, int(x * 32767)))


def onepole(samples: list[float], hz: float) -> list[float]:
    a = 1 - math.exp(-2 * math.pi * hz / SR)
    out, y = [], 0.0
    for s in samples:
        y += a * (s - y)
        out.append(y)
    return out


def synth_bike_alarm() -> list[int]:
    """Two-tone scooter alarm, alternating 800/1050 Hz every 280 ms."""
    out = []
    period, half, dur = 0.56, 0.28, 1.68
    for i in range(int(dur * SR)):
        t = i / SR
        f = 800.0 if (t % period) < half else 1050.0
        env = min(1.0, t / 0.02, (dur - t) / 0.05)
        out.append(f32(env * (0.5 * math.sin(2 * math.pi * f * t) + 0.15 * math.sin(4 * math.pi * f * t))))
    return out


def synth_capture_whistle() -> list[int]:
    """Referee two-peep whistle: 2.4 kHz carrier with a 32 Hz trill."""
    out = []
    for i in range(int(1.0 * SR)):
        t = i / SR
        env = 0.0
        for start, end in ((0.0, 0.35), (0.5, 0.95)):
            if start <= t < end:
                env = min(1.0, (t - start) / 0.02, (end - t) / 0.08)
        trill = 0.55 + 0.45 * math.sin(2 * math.pi * 32 * t)
        out.append(f32(env * trill * 0.8 * math.sin(2 * math.pi * 2400 * t)))
    return out


def synth_breath_heavy() -> list[int]:
    """Two laboured breath cycles: low-passed noise with a heaving envelope."""
    rng = random.Random(7)
    noise = onepole([rng.uniform(-1, 1) for _ in range(int(3.2 * SR))], 700)
    out = []
    for i, n in enumerate(noise):
        t = i / SR
        breath = (0.5 + 0.5 * math.sin(2 * math.pi * 0.62 * t - math.pi / 2)) ** 1.7
        out.append(f32(breath * n * 1.6))
    return out


def synth_slip(f0: float, f1: float, seconds: float) -> list[int]:
    """Cartoon slide: pitch falls from f0 to f1 under a noise skid."""
    rng = random.Random(11)
    n = int(seconds * SR)
    noise = onepole([rng.uniform(-1, 1) for _ in range(n)], 2400)
    out = []
    for i in range(n):
        t = i / SR
        k = t / seconds
        phase = 2 * math.pi * (f0 * t + (f1 - f0) * t * t / (2 * seconds))
        env = (1 - k) ** 1.5
        skid = 0.25 * noise[i] * math.exp(-4 * t)
        out.append(f32(env * (0.7 * math.sin(phase) + skid)))
    return out


def synth_ratchet(freq: float, ticks: int, gap: float) -> list[int]:
    """Ratchet wrench: a run of short metallic ticks, slightly decelerating."""
    out = [0] * int(0.6 * SR)
    pos = 0.0
    for n in range(ticks):
        idx = int(pos * SR)
        for i in range(int(0.03 * SR)):
            t = i / SR
            tick = (0.6 * math.sin(2 * math.pi * freq * t) + 0.35 * math.sin(2 * math.pi * freq * 0.5 * t))
            tick *= math.exp(-90 * t) * (1 - n / (ticks * 2))
            if idx + i < len(out):
                out[idx + i] += f32(tick)
        pos += gap * (1 + 0.04 * n)
    return [max(-32768, min(32767, s)) for s in out]


def synth_beep(freq: float = 880.0, seconds: float = 0.18) -> list[int]:
    return [f32(math.sin(2 * math.pi * freq * t) * math.exp(-10 * t) * min(1.0, t / 0.005))
            for t in (i / SR for i in range(int(seconds * SR)))]


def wet_footstep(base: list[int]) -> list[int]:
    """Kenney concrete step plus a synthetic squelch layered 20 ms in."""
    rng = random.Random(3)
    squelch = onepole([rng.uniform(-1, 1) for _ in range(int(0.2 * SR))], 900)
    out = [float(s) for s in base]
    off = int(0.02 * SR)
    for i, s in enumerate(squelch):
        if off + i < len(out):
            out[off + i] += f32(s * math.exp(-16 * i / SR) * 0.8)
    return [max(-32768, min(32767, int(s))) for s in onepole(out, 2600)]


# ---------------------------------------------------------------------------
# Manifest: every output file and where its source comes from.
# ---------------------------------------------------------------------------

def footsteps(prefix: str, count: int, synth=None) -> list[dict]:
    return [{
        "out": f"{prefix}_{i + 1:02d}.ogg",
        "kind": "sfx",
        "src": pack("impact-sounds", f"Audio/footstep_concrete_{i:03d}.ogg"),
        "synth_mix": synth,
    } for i in range(count)]


def sfx(name: str, rel: str) -> dict:
    return {"out": name, "kind": "sfx", "src": rel}


JOBS: list[dict] = [
    *footsteps("footstep_dry", 5),
    *footsteps("footstep_wet", 4, synth=wet_footstep),
    {"out": "slip_01.ogg", "kind": "sfx", "synth": lambda: synth_slip(700, 250, 0.55)},
    {"out": "slip_02.ogg", "kind": "sfx", "synth": lambda: synth_slip(620, 220, 0.45)},
    {"out": "breath_heavy.ogg", "kind": "sfx", "synth": synth_breath_heavy},
    sfx("lockpick_click_01.ogg", pack("rpg-audio", "Audio/metalClick.ogg")),
    sfx("lockpick_click_02.ogg", pack("rpg-audio", "Audio/metalLatch.ogg")),
    sfx("trunk_open_01.ogg", pack("rpg-audio", "Audio/doorOpen_1.ogg")),
    sfx("trunk_open_02.ogg", pack("rpg-audio", "Audio/doorOpen_2.ogg")),
    sfx("trunk_close_01.ogg", pack("rpg-audio", "Audio/doorClose_1.ogg")),
    sfx("trunk_close_02.ogg", pack("rpg-audio", "Audio/doorClose_2.ogg")),
    {"out": "wrench_ratchet_01.ogg", "kind": "sfx", "synth": lambda: synth_ratchet(2800, 7, 0.055)},
    {"out": "wrench_ratchet_02.ogg", "kind": "sfx", "synth": lambda: synth_ratchet(2400, 6, 0.065)},
    sfx("cloth_rustle_01.ogg", pack("rpg-audio", "Audio/cloth1.ogg")),
    sfx("cloth_rustle_02.ogg", pack("rpg-audio", "Audio/cloth2.ogg")),
    sfx("cloth_rustle_03.ogg", pack("rpg-audio", "Audio/cloth3.ogg")),
    sfx("interact_cancel_01.ogg", pack("interface-sounds", "Audio/back_001.ogg")),
    sfx("interact_cancel_02.ogg", pack("interface-sounds", "Audio/back_002.ogg")),
    sfx("impact_clang_01.ogg", pack("impact-sounds", "Audio/impactMetal_heavy_000.ogg")),
    sfx("impact_clang_02.ogg", pack("impact-sounds", "Audio/impactMetal_heavy_001.ogg")),
    sfx("impact_clang_03.ogg", pack("impact-sounds", "Audio/impactMetal_heavy_002.ogg")),
    {"out": "bike_alarm.ogg", "kind": "sfx", "synth": synth_bike_alarm},
    sfx("theft_loss_01.ogg", pack("interface-sounds", "Audio/drop_001.ogg")),
    sfx("theft_loss_02.ogg", pack("interface-sounds", "Audio/drop_002.ogg")),
    sfx("ui_click_01.ogg", pack("interface-sounds", "Audio/click_001.ogg")),
    sfx("ui_click_02.ogg", pack("interface-sounds", "Audio/click_002.ogg")),
    sfx("ui_click_03.ogg", pack("interface-sounds", "Audio/click_003.ogg")),
    sfx("shop_buy_01.ogg", pack("rpg-audio", "Audio/handleCoins.ogg")),
    sfx("shop_buy_02.ogg", pack("rpg-audio", "Audio/handleCoins2.ogg")),
    sfx("queue_join.ogg", pack("interface-sounds", "Audio/select_001.ogg")),
    sfx("deposit_success.ogg", pack("interface-sounds", "Audio/confirmation_002.ogg")),
    sfx("deposit_replace.ogg", pack("interface-sounds", "Audio/confirmation_004.ogg")),
    sfx("countdown_tick.ogg", pack("interface-sounds", "Audio/tick_001.ogg")),
    {"out": "countdown_beep.ogg", "kind": "sfx", "synth": synth_beep},
    sfx("round_start.ogg", pack("digital-audio", "Audio/twoTone1.ogg")),
    sfx("round_end.ogg", pack("digital-audio", "Audio/lowThreeTone.ogg")),
    {"out": "capture_whistle.ogg", "kind": "sfx", "synth": synth_capture_whistle},
    sfx("guard_door_01.ogg", pack("rpg-audio", "Audio/doorClose_3.ogg")),
    sfx("guard_door_02.ogg", pack("rpg-audio", "Audio/doorClose_4.ogg")),
    {"out": "sting_round_win.ogg", "kind": "music",
     "src": pack("music-jingles", "Audio/Steel jingles/jingles_STEEL01.ogg")},
    {"out": "sting_round_lose.ogg", "kind": "music",
     "src": pack("music-jingles", "Audio/Pizzicato jingles/jingles_PIZZI03.ogg")},
    {"out": "music_match_victory.ogg", "kind": "music",
     "src": pack("music-jingles", "Audio/Sax jingles/jingles_SAX07.ogg")},
    {"out": "music_menu.ogg", "kind": "music", "src": oga_file("oga_menu_music_awesomeness.wav")},
    {"out": "music_round_sunny.ogg", "kind": "music", "src": oga_file("oga_town_theme.mp3")},
    {"out": "music_round_rainy.ogg", "kind": "music", "src": oga_file("oga_snowfall_loop.ogg")},
    {"out": "music_chase.ogg", "kind": "music", "src": oga_file("oga_fight.ogg")},
    {"out": "ambience_sunny.ogg", "kind": "ambience", "src": oga_file("oga_park_birds.wav"),
     "trim": 120, "fade": 2},
    {"out": "ambience_rainy.ogg", "kind": "ambience", "src": oga_file("oga_rainy_night.ogg"),
     "trim": 120, "fade": 2},
]

KIND_DIR = {"sfx": "Sfx", "music": "Music", "ambience": "Ambience"}


# ---------------------------------------------------------------------------
# Encoding pipeline.
# ---------------------------------------------------------------------------

def decode_mono(path: Path) -> list[int]:
    """Decode any source file to mono 16-bit samples at SR (for synth mixing)."""
    with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as tmp:
        tmp_path = Path(tmp.name)
    try:
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", str(path), "-ac", "1", "-ar", str(SR),
                        "-f", "wav", str(tmp_path)], check=True)
        with wave.open(str(tmp_path), "rb") as w:
            raw = w.readframes(w.getnframes())
        return list(struct.unpack(f"<{len(raw) // 2}h", raw))
    finally:
        tmp_path.unlink(missing_ok=True)


def write_mono_wav(path: Path, samples: list[int]) -> None:
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(b"".join(struct.pack("<h", s) for s in samples))


def ffprobe_duration(path: Path) -> float:
    out = subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration",
                          "-of", "csv=p=0", str(path)], capture_output=True, text=True, check=True)
    return float(out.stdout.strip())


def pre_filter(job: dict) -> str:
    chain = LEAD_TRIM
    if "trim" in job:
        length, fade = job["trim"], job.get("fade", 2)
        chain += (f",atrim=0:{length},afade=t=in:st=0:d={fade},"
                  f"afade=t=out:st={length - fade}:d={fade}")
    return chain


def loudnorm_two_pass(input_path: Path, wav_out: Path, level: float, channels: int, pre: str) -> None:
    probe = subprocess.run(
        ["ffmpeg", "-y", "-v", "info", "-i", str(input_path), "-af",
         f"{pre},loudnorm=I={level}:TP=-1.5:LRA=11:print_format=json",
         "-f", "null", "-"], capture_output=True, text=True, check=True)
    stats = json.loads(probe.stderr[probe.stderr.rfind("{"):probe.stderr.rfind("}") + 1])
    measured = (f"measured_I={stats['input_i']}:measured_TP={stats['input_tp']}:"
                f"measured_LRA={stats['input_lra']}:measured_thresh={stats['input_thresh']}:"
                f"offset={stats['target_offset']}")
    subprocess.run(
        ["ffmpeg", "-y", "-v", "error", "-i", str(input_path), "-af",
         f"{pre},loudnorm=I={level}:TP=-1.5:LRA=11:{measured}:linear=true",
         "-ar", str(SR), "-ac", str(channels), "-f", "wav", str(wav_out)], check=True)


def peak_normalize(input_path: Path, wav_out: Path, channels: int, pre: str) -> None:
    probe = subprocess.run(
        ["ffmpeg", "-y", "-v", "info", "-i", str(input_path), "-af", f"{pre},volumedetect",
         "-f", "null", "-"], capture_output=True, text=True, check=True)
    peak = float(next(l.split("max_volume:")[1].replace("dB", "").strip()
                      for l in probe.stderr.splitlines() if "max_volume" in l))
    subprocess.run(
        ["ffmpeg", "-y", "-v", "error", "-i", str(input_path), "-af", f"{pre},volume={PEAK_DBFS - peak}dB",
         "-ar", str(SR), "-ac", str(channels), "-f", "wav", str(wav_out)], check=True)


def main() -> int:
    work = Path(tempfile.mkdtemp(prefix="hh-audio-"))
    failures = 0
    for job in JOBS:
        out_path = OUT / KIND_DIR[job["kind"]] / job["out"]
        out_path.parent.mkdir(parents=True, exist_ok=True)
        channels = CHANNELS[job["kind"]]
        pre = pre_filter(job)
        try:
            if "synth" in job:
                input_path = work / (Path(job["out"]).stem + ".raw.wav")
                write_mono_wav(input_path, job["synth"]())
            elif "synth_mix" in job and job["synth_mix"]:
                input_path = work / (Path(job["out"]).stem + ".raw.wav")
                write_mono_wav(input_path, job["synth_mix"](decode_mono(Path(job["src"]))))
            else:
                input_path = Path(job["src"])

            duration = job.get("trim") or ffprobe_duration(input_path)
            norm_wav = work / (Path(job["out"]).stem + ".norm.wav")
            if duration >= LOUDNORM_MIN_SECONDS:
                loudnorm_two_pass(input_path, norm_wav, LUFS[job["kind"]], channels, pre)
            else:
                peak_normalize(input_path, norm_wav, channels, pre)

            subprocess.run(["oggenc", "-q", "5", "-o", str(out_path), str(norm_wav)],
                           check=True, capture_output=True)
            print(f"{job['out']:42s} {duration:6.2f}s {out_path.stat().st_size / 1024:7.1f} KiB")
        except Exception as exc:  # report every failure, keep going
            failures += 1
            print(f"FAILED {job['out']}: {exc}", file=sys.stderr)
    print(f"\n{len(JOBS) - failures}/{len(JOBS)} clips written to {OUT}")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
