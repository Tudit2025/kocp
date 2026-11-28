"""Download public CC0 audio; pin hashes and retain publisher evidence locally."""
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import hashlib
import html
import json
import re
import urllib.request
from urllib.parse import unquote, urljoin, urlsplit

HERE = Path(__file__).resolve().parent
SOURCES = HERE / 'Sources'
SPECS = [
    ('exploration', 'Exploration Theme', 'Cleyton Kauffman', 'https://opengameart.org/content/exploration-theme', 'exploration_theme.zip'),
    ('infiltration', 'Infiltration', 'Adiutorium', 'https://opengameart.org/content/infiltration', 'infiltration_2.mp3'),
    ('pressure', 'Pressure', 'yd', 'https://opengameart.org/content/pressure', 'Pressure.ogg'),
    ('forest', 'Forest Ambience', 'TinyWorlds', 'https://opengameart.org/content/forest-ambience', 'Forest_Ambience.mp3'),
    ('birds', 'Birds and Wind - Ambient', 'Spring Spring; bird sounds: isaiah658, syncopika, pauliuw', 'https://opengameart.org/content/birds-and-wind-ambient-birds-wind-and-synth', 'Birds and Wind - Ambient_1.ogg'),
    ('helicopter', 'Helicopter SFX', 'WuxiaScrub', 'https://opengameart.org/content/helicopter-sfx', 'heli_0.ogg'),
    ('interface', 'Interface Sounds', 'Kenney', 'https://kenney.nl/assets/interface-sounds', None),
    ('rpg', 'RPG Audio', 'Kenney', 'https://kenney.nl/assets/rpg-audio', None),
    ('impact', 'Impact Sounds', 'Kenney', 'https://kenney.nl/assets/impact-sounds', None),
    ('digital', 'Digital Audio', 'Kenney', 'https://kenney.nl/assets/digital-audio', None),
]


def get(url, referer=None):
    headers = {'User-Agent': 'KOCP-Audio-Collection/1.0'}
    if referer:
        headers['Referer'] = referer
    with urllib.request.urlopen(urllib.request.Request(url, headers=headers), timeout=60) as response:
        return response.read()


def sha(data):
    return hashlib.sha256(data).hexdigest()


def collect(spec, pinned):
    key, title, author, page_url, basename = spec
    folder = SOURCES / key
    folder.mkdir(parents=True, exist_ok=True)
    receipt = folder / 'source.json'
    prior = pinned.get(key) or (json.loads(receipt.read_text('utf-8')) if receipt.exists() else None)
    if prior and (folder / prior['filename']).exists():
        assert sha((folder / prior['filename']).read_bytes()) == prior['sha256'], key
        assert sha((folder / 'publisher.html').read_bytes()) == prior['evidence_sha256'], key
        return prior
    page = (folder / 'publisher.html').read_bytes() if (folder / 'publisher.html').exists() else get(page_url)
    markup = page.decode('utf-8')
    if 'creativecommons.org/publicdomain/zero/1.0' not in markup:
        raise ValueError('CC0 publisher evidence missing: ' + page_url)
    if basename is None:
        token = re.search(r"data-download-id=['\"]([^'\"]+)", markup)[1]
        endpoint = 'https://kenney.nl/download-link/' + token
        download_url = json.loads(get(endpoint, page_url))['url']
        basename = 'kenney_' + urlsplit(page_url).path.rsplit('/', 1)[1] + '.zip'
        # Signed URLs expire; record the official resolver, not its temporary token.
        recorded_url = endpoint
    else:
        links = [html.unescape(x) for x in re.findall(r'href=[\"\x27]([^\"\x27]+)', markup)]
        download_url = next(urljoin(page_url, x) for x in links if unquote(urlsplit(x).path).endswith('/' + basename))
        recorded_url = download_url
    data = (folder / basename).read_bytes() if (folder / basename).exists() else get(download_url, page_url)
    if prior and sha(data) != prior['sha256']:
        raise ValueError('Upstream source changed; refusing to replace pinned audio: ' + key)
    (folder / basename).write_bytes(data)
    (folder / 'publisher.html').write_bytes(page)
    record = dict(id=key, title=title, author=author, page=page_url, download=recorded_url,
                  filename=basename, bytes=len(data), sha256=sha(data), evidence_sha256=sha(page),
                  license='CC0-1.0', license_url='https://creativecommons.org/publicdomain/zero/1.0/',
                  accessed_date='2026-11-28')
    receipt.write_text(json.dumps(record, ensure_ascii=False, indent=2) + '\n', 'utf-8')
    print(key, len(data), 'bytes', flush=True)
    return record


def main():
    SOURCES.mkdir(parents=True, exist_ok=True)
    manifest_path = SOURCES / 'manifest.json'
    old = json.loads(manifest_path.read_text('utf-8')) if manifest_path.exists() else {'sources': []}
    pinned = {x['id']: x for x in old['sources']}
    with ThreadPoolExecutor(max_workers=4) as pool:
        records = list(pool.map(lambda spec: collect(spec, pinned), SPECS))
    manifest_path.write_text(json.dumps({'version': 1, 'sources': records}, ensure_ascii=False, indent=2) + '\n', 'utf-8')
    print('Verified', len(records), 'sources')


if __name__ == '__main__':
    main()
