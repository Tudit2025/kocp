"""Bundle the existing park capture into the self-contained UI design preview."""
from pathlib import Path
from io import BytesIO
import base64
import re
from PIL import Image

directory = Path(__file__).resolve().parent
project = directory.parents[1]
source = project / 'Assets/Game/ParkVisualReview/Preview/ParkReference_Clean.png'
target = directory / 'wetland-signage.html'
buffer = BytesIO()
with Image.open(source) as picture:
    picture.convert('RGB').save(buffer, format='WEBP', quality=78, method=6)
data_url = 'data:image/webp;base64,' + base64.b64encode(buffer.getvalue()).decode('ascii')
fragment = target.read_text(encoding='utf-8')
fragment = re.sub(r"--park-photo:url\('[^']*'\)", lambda _: "--park-photo:url('" + data_url + "')", fragment, count=1)
# Supporting labels must remain legible at the actual inline preview size.
fragment = re.sub(r'font-size:(?:[7-9]|10)px', 'font-size:11px', fragment)
target.write_text(fragment, encoding='utf-8')
assert len(fragment.encode('utf-8')) < 1_000_000
assert '__PARK_BACKGROUND_DATA__' not in fragment
print(f'Bundled preview: {target.name}, {len(fragment.encode("utf-8")):,} bytes')
