import json
import os
import re
from pathlib import Path


manifest_path = Path(os.environ["FLATHUB_MANIFEST_PATH"])
release_tag = os.environ["RELEASE_TAG"]
release_commit = os.environ["RELEASE_COMMIT"]

if not re.fullmatch(r"[0-9a-f]{40,64}", release_commit):
    raise ValueError("Release commit must be a full Git commit hash")
if not release_tag:
    raise ValueError("Release tag must not be empty")

manifest_text = manifest_path.read_text(encoding="utf-8")
git_source_pattern = re.compile(
    r"(?m)^(?P<indent>[ \t]*)- type: git\n"
    r"(?P<properties>(?:(?P=indent)  [^\n]*\n)*)"
)
matching_sources = []

for source_match in git_source_pattern.finditer(manifest_text):
    source_properties = source_match.group("properties")
    if "url: https://github.com/DSPaul/COMPASS" in source_properties:
        matching_sources.append(source_match)

if len(matching_sources) != 1:
    raise ValueError(
        "Expected exactly one COMPASS git source in the Flathub manifest, "
        f"found {len(matching_sources)}"
    )

source_match = matching_sources[0]
source_indent = source_match.group("indent")
property_indent = f"{source_indent}  "
preserved_properties = []

for property_line in source_match.group("properties").splitlines(keepends=True):
    property_name = property_line.strip().split(":", maxsplit=1)[0]
    if property_name not in {"tag", "commit"}:
        preserved_properties.append(property_line)

updated_source = (
    f"{source_indent}- type: git\n"
    + "".join(preserved_properties)
    + f"{property_indent}tag: {json.dumps(release_tag)}\n"
    + f"{property_indent}commit: {json.dumps(release_commit)}\n"
)
updated_manifest_text = (
    manifest_text[: source_match.start()]
    + updated_source
    + manifest_text[source_match.end() :]
)

manifest_path.write_text(updated_manifest_text, encoding="utf-8")
