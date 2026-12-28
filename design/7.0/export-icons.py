"""Export editable SVG copies from the actual Avalonia toolbar paths."""
import argparse
from pathlib import Path
from xml.etree import ElementTree as ET

base = Path(__file__).resolve().parent
source = base.parents[1] / 'src/ForkPlus/Theme/Styles/ToolbarIcons.axaml'
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--check', action='store_true', help='report stale or missing exports')
args = parser.parse_args()
root = ET.parse(source).getroot()
key = '{http://schemas.microsoft.com/winfx/2006/xaml}Key'
theme = root.find('{*}ControlTheme')
props = {s.get('Property'): s.get('Value') for s in theme.findall('{*}Setter')}
folder = base / 'icons'
exports = {}
for shape in root.findall('{*}StreamGeometry'):
    name = shape.attrib[key].removeprefix('Toolbar.')
    svg = ET.Element('svg', xmlns='http://www.w3.org/2000/svg', width=props['Width'],
                     height=props['Height'], viewBox=f"0 0 {props['Width']} {props['Height']}",
                     fill='none', stroke='currentColor', **{
                         'stroke-width': props['StrokeThickness'],
                         'stroke-linecap': props['StrokeLineCap'].lower(),
                         'stroke-linejoin': props['StrokeJoin'].lower(),
                     })
    ET.SubElement(svg, 'path', d=shape.text.strip())
    exports[folder / (name + '.svg')] = ET.tostring(svg, encoding='unicode') + '\n'
if not exports:
    raise SystemExit(f'No icon geometry found in {source}')
if not args.check:
    folder.mkdir(exist_ok=True)
    for path, value in exports.items():
        path.write_text(value, encoding='utf-8')
stale = set(folder.glob('*.svg')) - exports.keys()
stale.update(p for p, value in exports.items()
             if not p.is_file() or p.read_text(encoding='utf-8') != value)
if stale:
    raise SystemExit('Check SVG exports: ' + ', '.join(p.name for p in sorted(stale)))
print(f'{len(exports)} toolbar SVGs match {source.name}')
