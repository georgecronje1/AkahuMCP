"""Check the commits introduced by a pull request, including its proposed merge."""

import re
import subprocess
import sys


AKAHU_TOKEN = re.compile(rb"\b(?:app|user|access|refresh)_token_[a-z0-9_-]{8,}\b", re.IGNORECASE)
SQLITE_PATH = re.compile(rb"\.(?:db3?|sqlite3?)(?:-[^/]*)?$", re.IGNORECASE)
SQLITE_HEADERS = (b"SQLite format 3\x00", b"\x37\x7f\x06\x82", b"\x37\x7f\x06\x83", b"\xd9\xd5\x05\xf9\x20\xa1\x63\xd7")


def git(*args):
    return subprocess.check_output(["git", *args])


def check_history(base_commit):
    commits = git("rev-list", f"{base_commit}..HEAD").decode("ascii").splitlines()
    checked_blobs = set()
    for commit in commits:
        if AKAHU_TOKEN.search(git("cat-file", "commit", commit)):
            raise SystemExit(f"Possible Akahu credential in commit {commit}.")

        entries = git("ls-tree", "-r", "-z", commit)
        for entry in entries.split(b"\0")[:-1]:
            metadata, path = entry.split(b"\t", 1)
            _, object_type, object_id = metadata.decode("ascii").split()
            if AKAHU_TOKEN.search(path):
                raise SystemExit(f"Possible Akahu credential in a filename in commit {commit}.")
            if SQLITE_PATH.search(path):
                raise SystemExit(f"SQLite filename in commit {commit}: {path!r}")
            if object_type != "blob" or object_id in checked_blobs:
                continue

            content = git("cat-file", "blob", object_id)
            if AKAHU_TOKEN.search(content):
                raise SystemExit(f"Possible Akahu credential in blob {object_id} in commit {commit}.")
            if content.startswith(SQLITE_HEADERS):
                raise SystemExit(f"SQLite file content in commit {commit}: {path!r}")
            checked_blobs.add(object_id)

    print(f"Privacy checks passed for {len(commits)} commits and {len(checked_blobs)} Git blobs.")


if __name__ == "__main__":
    if len(sys.argv) != 2 or not re.fullmatch(r"[0-9a-f]{40}", sys.argv[1]):
        raise SystemExit("Pass the full Git SHA of the pull request base commit.")
    check_history(sys.argv[1])
