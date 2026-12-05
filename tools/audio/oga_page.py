"""Summarise an OpenGameArt page (HTML on stdin): title, author, licences, tags, body, files."""
import sys, re, html
t = sys.stdin.read()
def g(p):
    m = re.search(p, t, re.S); return html.unescape(m.group(1)).strip() if m else "?"
title = g(r'property="dc:title"><h2>(.*?)</h2>')
author = g(r'field-name-author-submitter.*?<a href="[^"]+">(.*?)</a>')
lic_block = g(r'field-name-field-art-licenses(.*?)field-name-(?:collect|favorites)')
lics = re.findall(r"license-name'>(.*?)<", lic_block)
tags = re.findall(r'field_art_tags_tid=[^"]*"[^>]*>(.*?)</a>', t)
body = g(r'field-name-body.*?content:encoded">(.*?)</div>')
body = re.sub(r"<[^>]+>", " ", body); body = re.sub(r"\s+", " ", body)[:600]
files = re.findall(r'<a href="(https://opengameart.org/sites/default/files/[^"]+)" type="[^";]*; length=(\d+)"', t)
print("TITLE:", title, "| AUTHOR:", author, "| LICENCES:", lics)
print("TAGS:", ", ".join(tags[:20]))
print("BODY:", body)
for u, l in files: print("FILE: %s (%.1f MB)" % (u, int(l) / 1e6))
