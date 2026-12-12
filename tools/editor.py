"""Make the offline editor with hashes for exactly the embedded CSS and JS."""
from pathlib import Path
import hashlib, base64, sys
studio = Path(__file__).resolve().parents[1] / 'src/Admin.Windows/Studio'
html = (studio/'index.html').read_text(encoding='utf-8')
for ext,kind,tag,placeholder in [
    ('css','style','style','<link rel="stylesheet" href="studio.css">'),
    ('js','script','script','<script src="studio.js"></script>')]:
    body = (studio/('studio.'+ext)).read_text(encoding='utf-8')
    digest = base64.b64encode(hashlib.sha256(body.encode()).digest()).decode()
    assert ('</'+tag) not in body.lower()
    html = html.replace(kind+"-src 'self'",kind+"-src 'sha256-"+digest+"'")
    html = html.replace(placeholder,f'<{tag}>{body}</{tag}>')
Path(sys.argv[1]).write_bytes(html.encode('utf-8'))
