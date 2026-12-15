#!/usr/bin/env python3
"""Create or check a SHA-256 manifest for explicitly selected shared files."""

import argparse
import hashlib
import json
import os
import re
import stat
import sys
import tempfile
from pathlib import Path, PureWindowsPath


def is_link(path):
    info = path.lstat()
    return stat.S_ISLNK(info.st_mode) or getattr(info, "st_reparse_tag", None) in (
        getattr(stat, "IO_REPARSE_TAG_SYMLINK", 0xA000000C),
        getattr(stat, "IO_REPARSE_TAG_MOUNT_POINT", 0xA0000003),
    )


def root_path(value):
    root = Path(value).expanduser()
    if is_link(root):
        raise ValueError("The selected root must not be a symlink or junction")
    root = root.resolve(strict=True)
    if not root.is_dir():
        raise ValueError("The selected root is not a directory")
    return root


def relative_name(value, *, command_line=False):
    if not isinstance(value, str) or not value or "\x00" in value:
        raise ValueError("File paths must be nonempty relative strings")
    if PureWindowsPath(value).drive:
        raise ValueError("Absolute and drive-relative file paths are not allowed")
    name = value.replace("\\", "/") if command_line else value
    if "\\" in name or name.startswith("/") or any(part in ("", ".", "..") for part in name.split("/")):
        raise ValueError("File paths must be canonical relative paths without . or ..")
    return name


def selected_file(root, name):
    name = relative_name(name)
    path = root
    for part in name.split("/"):
        path = path / part
        if is_link(path):
            raise ValueError("Symlink or junction in selected path: " + name)
    try:
        path.resolve(strict=True).relative_to(root)
    except ValueError as error:
        raise ValueError("Selected file escapes the root: " + name) from error
    if not stat.S_ISREG(path.stat().st_mode):
        raise ValueError("Selected path is not a regular file: " + name)
    return path


def identity(info):
    return info.st_dev, info.st_ino, info.st_size, info.st_mtime_ns


def fingerprint(root, name):
    path = selected_file(root, name)
    expected = path.stat()
    flags = os.O_RDONLY | getattr(os, "O_BINARY", 0) | getattr(os, "O_NOFOLLOW", 0)
    descriptor = os.open(path, flags)
    with os.fdopen(descriptor, "rb") as stream:
        before = os.fstat(stream.fileno())
        if not stat.S_ISREG(before.st_mode) or identity(before) != identity(expected):
            raise ValueError("Selected file changed before reading: " + name)
        digest = hashlib.sha256()
        length = 0
        while True:
            chunk = stream.read(1024 * 1024)
            if not chunk:
                break
            digest.update(chunk)
            length += len(chunk)
        after = os.fstat(stream.fileno())
    current = selected_file(root, name).stat()
    if identity(before) != identity(after) or identity(after) != identity(current) or length != before.st_size:
        raise ValueError("Selected file changed while reading: " + name)
    return {"path": name, "size": length, "sha256": digest.hexdigest()}


def atomic_manifest(output, manifest):
    output = Path(output).expanduser()
    if output.exists() or output.is_symlink():
        if is_link(output):
            raise ValueError("The output manifest must not be a symlink or junction")
    temporary = None
    try:
        with tempfile.NamedTemporaryFile(mode="w", encoding="utf-8", newline="\n",
                                         dir=output.parent, prefix=".manifest-", suffix=".tmp",
                                         delete=False) as stream:
            temporary = Path(stream.name)
            json.dump(manifest, stream, ensure_ascii=False, indent=2)
            stream.write("\n")
            stream.flush()
            os.fsync(stream.fileno())
        os.replace(temporary, output)
    finally:
        if temporary is not None:
            temporary.unlink(missing_ok=True)


def create_manifest(root_value, names, output):
    root = root_path(root_value)
    names = [relative_name(value, command_line=True) for value in names]
    if not names or len(set(names)) != len(names):
        raise ValueError("Select at least one file, without duplicate paths")
    output_path = Path(output).expanduser().resolve()
    entries = []
    for name in names:
        path = selected_file(root, name)
        if path.resolve() == output_path:
            raise ValueError("The output manifest would overwrite a selected input file")
        entries.append(fingerprint(root, name))
    manifest = {"version": 1, "algorithm": "sha256", "files": entries}
    atomic_manifest(output, manifest)
    return manifest


def load_manifest(path):
    path = Path(path).expanduser()
    if is_link(path):
        raise ValueError("The input manifest must not be a symlink or junction")
    with path.open(encoding="utf-8-sig") as stream:
        try:
            manifest = json.load(stream)
        except json.JSONDecodeError as error:
            raise ValueError("Invalid or incomplete manifest JSON") from error
    if (not isinstance(manifest, dict) or type(manifest.get("version")) is not int or
            manifest["version"] != 1 or manifest.get("algorithm") != "sha256"):
        raise ValueError("Expected manifest version 1 with algorithm sha256")
    entries = manifest.get("files")
    if not isinstance(entries, list) or not entries:
        raise ValueError("The manifest must contain at least one file")
    names = set()
    for entry in entries:
        if not isinstance(entry, dict):
            raise ValueError("Manifest file entries must be objects")
        name = relative_name(entry.get("path"))
        if name in names:
            raise ValueError("Duplicate manifest path: " + name)
        names.add(name)
        if type(entry.get("size")) is not int or entry["size"] < 0:
            raise ValueError("Invalid file size in manifest: " + name)
        if not isinstance(entry.get("sha256"), str) or not re.fullmatch(r"[0-9a-f]{64}", entry["sha256"]):
            raise ValueError("Invalid SHA-256 in manifest: " + name)
    return entries


def check_manifest(root_value, manifest_path):
    root = root_path(root_value)
    entries = load_manifest(manifest_path)
    issues = []
    matched = 0
    for entry in entries:
        name = entry["path"]
        try:
            actual = fingerprint(root, name)
        except (OSError, ValueError) as error:
            issues.append({"path": name, "reason": str(error)})
            continue
        if actual["size"] != entry["size"]:
            issues.append({"path": name, "reason": "size mismatch"})
        elif actual["sha256"] != entry["sha256"]:
            issues.append({"path": name, "reason": "SHA-256 mismatch"})
        else:
            matched += 1
    return {"status": "failed" if issues else "passed", "expected_files": len(entries),
            "matched_files": matched, "issues": issues}


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    create = commands.add_parser("create", help="Hash only explicitly selected relative files")
    create.add_argument("--root", required=True, type=Path, help="Explicit source root")
    create.add_argument("--file", required=True, action="append", dest="files", help="Relative file; repeat for every selected file")
    create.add_argument("--output", required=True, type=Path, help="Manifest path; parent directory must exist")
    check = commands.add_parser("check", help="Check all manifest entries against a destination root")
    check.add_argument("--root", required=True, type=Path, help="Explicit destination root")
    check.add_argument("--manifest", required=True, type=Path, help="Previously generated manifest")
    args = parser.parse_args(argv)
    try:
        if args.command == "create":
            manifest = create_manifest(args.root, args.files, args.output)
            report = {"status": "created", "files": len(manifest["files"]), "manifest": str(args.output)}
        else:
            report = check_manifest(args.root, args.manifest)
    except (OSError, ValueError) as error:
        report = {"status": "failed", "issues": [{"reason": str(error)}]}
    print(json.dumps(report, ensure_ascii=False))
    return 1 if report["status"] == "failed" else 0


if __name__ == "__main__":
    sys.exit(main())
