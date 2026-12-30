#!/usr/bin/env python3
"""Every relative link in a document leads to a file and, when it names one, to a heading."""
import pathlib
import re
import sys

root = pathlib.Path(__file__).resolve().parent.parent
broken = []
for document in root.rglob("*.md"):
    for link in re.findall(r"\]\(([^)\s]+)\)", document.read_text()):
        if link.startswith("http"):
            continue
        path, _, heading = link.partition("#")
        target = document.parent / path if path else document
        if not target.exists():
            broken.append(f"{document.relative_to(root)}: {link}")
        elif heading:
            titles = re.findall(r"^#+ (.+)$", target.read_text(), re.M)
            if heading not in {re.sub(r"[^\w\- ]", "", title.lower()).replace(" ", "-") for title in titles}:
                broken.append(f"{document.relative_to(root)}: {link}")
print("\n".join(broken) or "All links are good.")
sys.exit(1 if broken else 0)
