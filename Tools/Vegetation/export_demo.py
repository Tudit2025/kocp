"""Encode the actual Unity capture frames; run from the project root."""
import argparse
from pathlib import Path
import shutil
import subprocess


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--frames', type=Path, default=Path('Temp/DynamicGrassFrames'))
    parser.add_argument('--output', type=Path, default=Path('Tools/Vegetation'))
    args = parser.parse_args()
    ffmpeg = shutil.which('ffmpeg')
    if not ffmpeg:
        raise RuntimeError('ffmpeg is required on PATH')
    for i in range(120):
        if not (args.frames / f'{i:04}.png').is_file():
            raise RuntimeError(f'Missing capture frame {i}')
    args.output.mkdir(parents=True, exist_ok=True)
    movie = args.output / 'DynamicGrassDemo.mp4'
    animation = args.output / 'DynamicGrassDemo.gif'
    common = [ffmpeg, '-y', '-hide_banner', '-loglevel', 'error']
    subprocess.run(common + ['-framerate', '15', '-i', str(args.frames / '%04d.png'),
        '-frames:v', '120', '-c:v', 'libx264', '-crf', '18', '-pix_fmt', 'yuv420p', '-movflags', '+faststart', str(movie)], check=True)
    palette = 'fps=15,scale=1000:-2:flags=lanczos,split[s0][s1];[s0]palettegen=max_colors=128:stats_mode=diff[p];[s1][p]paletteuse=dither=bayer:bayer_scale=3'
    subprocess.run(common + ['-i', str(movie), '-vf', palette, '-loop', '0', str(animation)], check=True)
    for file in (movie, animation):
        print(f'{file}: {file.stat().st_size:,} bytes')


if __name__ == '__main__':
    main()
