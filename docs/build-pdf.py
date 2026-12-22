#!/usr/bin/env python3
"""Builds docs/Photo-Gallery-Pro-Guide.pdf from docs/rockumentation/*.md and docs/images.
Run: python3 docs/build-pdf.py   (needs Google Chrome; no other dependencies)"""
import glob, html, os, re, subprocess, sys

DOCS = os.path.dirname(os.path.abspath(__file__))
BOOK = 'https://rock.vrl.church/rockumentation/photo-gallery-pro'
VERSION = '1.0.0'
CHROME = '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'
PRINT_IMAGES = {'share-guest': 'share-guest-print'}   # animated images: a still for print

def image(name):
    name = PRINT_IMAGES.get(name, name)
    for ext in ('jpg', 'png'):
        p = os.path.join(DOCS, 'images', name + '.' + ext)
        if os.path.exists(p):
            return 'images/' + name + '.' + ext
    sys.exit('missing image ' + name)

def slug(title):
    return re.sub(r'[^a-z0-9]+', '-', title.lower().replace("'", '')).strip('-')

def inline(t):
    codes = []
    def keep(m):
        codes.append('<code>' + html.escape(m.group(1)) + '</code>')
        return '\x00%d\x00' % (len(codes) - 1)
    t = re.sub(r'`([^`]+)`', keep, t)
    t = html.escape(t, quote=False)
    def link(m):
        text, url = m.group(1), m.group(2)
        if url.startswith(BOOK):
            rest = url[len(BOOK):].strip('/')
            url = '#' + (rest or 'overview')
        return '<a href="%s">%s</a>' % (html.escape(url), text)
    t = re.sub(r'\[([^\]]+)\]\(([^)\s]+)\)', link, t)
    t = re.sub(r'\*\*(.+?)\*\*', r'<strong>\1</strong>', t)
    t = re.sub(r'(?<![\w*])\*(?!\s)(.+?)(?<!\s)\*(?![\w*])', r'<em>\1</em>', t)
    return re.sub('\x00(\\d+)\x00', lambda m: codes[int(m.group(1))], t)

def render(md):
    out, lines, i = [], md.split('\n'), 0
    while i < len(lines):
        line = lines[i]
        if not line.strip():
            i += 1; continue
        m = re.match(r'(#{2,6}) (.*)', line)
        if m:
            level = len(m.group(1))
            if level == 2:          # only the Overview's own "## Overview"
                i += 1; continue
            out.append('<h%d>%s</h%d>' % (level - 1, inline(m.group(2)), level - 1)); i += 1; continue
        m = re.match(r'!\[([^\]]*)\]\(\{\{img:([^}]+)\}\}\)\s*$', line)
        if m:
            out.append('<figure><img src="%s" alt="%s"><figcaption>%s</figcaption></figure>'
                       % (image(m.group(2)), html.escape(m.group(1)), inline(m.group(1))))
            i += 1; continue
        if line.startswith('|'):
            rows = []
            while i < len(lines) and lines[i].startswith('|'):
                rows.append([c.strip() for c in lines[i].strip().strip('|').split('|')]); i += 1
            head, body = rows[0], [r for r in rows[1:] if not re.match(r'^[-: ]+$', ''.join(r))]
            out.append('<table><thead><tr>' + ''.join('<th>%s</th>' % inline(c) for c in head) + '</tr></thead><tbody>'
                       + ''.join('<tr>' + ''.join('<td>%s</td>' % inline(c) for c in r) + '</tr>' for r in body)
                       + '</tbody></table>')
            continue
        m = re.match(r'(- |\d+\. )', line)
        if m:
            tag = 'ul' if line.startswith('- ') else 'ol'
            items = []
            while i < len(lines) and re.match(r'(- |\d+\. )', lines[i]):
                items.append(re.sub(r'^(- |\d+\. )', '', lines[i])); i += 1
            out.append('<%s>%s</%s>' % (tag, ''.join('<li>%s</li>' % inline(x) for x in items), tag))
            continue
        para = []
        while i < len(lines) and lines[i].strip() and not re.match(r'(#{2,6} |!\[|\||- |\d+\. )', lines[i]):
            para.append(lines[i]); i += 1
        out.append('<p>%s</p>' % inline(' '.join(para)))
    return '\n'.join(out)

chapters = []
for f in sorted(glob.glob(os.path.join(DOCS, 'rockumentation', '[0-9][0-9]-*.md'))):
    title, body = open(f, encoding='utf-8').read().split('\n', 1)
    anchor = 'overview' if f.endswith('01-overview.md') else slug(title)
    chapters.append((anchor, 'Overview' if anchor == 'overview' else title, render(body)))

toc = ''.join('<li><a href="#%s">%s</a></li>' % (a, html.escape(t)) for a, t, _ in chapters)
body = ''.join('<section class="chapter" id="%s"><h1>%s</h1>%s</section>' % (a, html.escape(t), b) for a, t, b in chapters)
page = """<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><title>Photo Gallery Pro guide</title><style>
@page { size: Letter; margin: 0.75in 0.75in 0.8in; @bottom-center { content: counter(page); font: 9pt -apple-system, Helvetica, sans-serif; color: #888; } }
@page :first { @bottom-center { content: none; } }
body { font: 10.5pt/1.5 -apple-system, "Helvetica Neue", Helvetica, Arial, sans-serif; color: #222; }
.cover { height: 9.2in; display: flex; flex-direction: column; justify-content: center; }
.cover img { width: 100%; border-radius: 10px; }
.cover h1 { font-size: 26pt; margin: 0.4in 0 0.05in; color: #316138; }
.cover p { margin: 0; color: #555; font-size: 12pt; }
.toc { break-before: page; }
.toc ol { font-size: 12pt; line-height: 2; }
.toc a { color: #222; text-decoration: none; }
.chapter { break-before: page; }
h1 { font-size: 20pt; color: #316138; margin: 0 0 0.15in; }
h2 { font-size: 13pt; margin: 0.25in 0 0.06in; break-after: avoid; }
h3 { font-size: 11pt; margin: 0.18in 0 0.04in; break-after: avoid; }
a { color: #316138; }
code { font: 9pt Menlo, monospace; background: #f1f3f1; padding: 0 3px; border-radius: 3px; }
table { border-collapse: collapse; width: 100%; margin: 0.1in 0; font-size: 9.5pt; break-inside: avoid; }
th, td { border: 1px solid #d5dad5; padding: 4px 7px; text-align: left; vertical-align: top; }
th { background: #eef2ee; }
figure { margin: 0.12in 0; break-inside: avoid; text-align: center; }
figure img { max-width: 100%; max-height: 4.6in; border: 1px solid #ddd; border-radius: 6px; }
figcaption { font-size: 8.5pt; color: #777; margin-top: 3px; }
li { margin: 2px 0; }
</style></head><body>
<div class="cover"><img src="images/cover.jpg" alt=""><h1>Photo Gallery Pro user guide</h1><p>Version """ + VERSION + """ &middot; December 2026</p>
<p>The latest version is online at <a href=\"""" + BOOK + """\">rock.vrl.church/rockumentation/photo-gallery-pro</a></p></div>
<div class="toc"><h1>Contents</h1><ol>""" + toc + """</ol></div>""" + body + "</body></html>"

src = os.path.join(DOCS, 'guide-print.html')
open(src, 'w', encoding='utf-8').write(page)
pdf = os.path.join(DOCS, 'Photo-Gallery-Pro-Guide.pdf')
subprocess.run([CHROME, '--headless', '--disable-gpu', '--no-pdf-header-footer', '--print-to-pdf=' + pdf, 'file://' + src],
               check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
os.remove(src)
print(pdf, os.path.getsize(pdf))
