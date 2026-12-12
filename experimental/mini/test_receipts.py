"""Exercise read/unread transitions against a disposable SQLite database."""
import json
from pathlib import Path
import shutil
import sqlite3
import subprocess
import tempfile

build = Path(__file__).resolve().parents[2] / "outputs" / "MiniLab-preview"
thread = "11111111-1111-4111-8111-111111111111"
turn = "22222222-2222-4222-8222-222222222222"
with tempfile.TemporaryDirectory(dir=build) as temp:
    root = Path(temp)
    for name in ("MiniLab.exe", "MiniLab.exe.config"):
        shutil.copyfile(build / name, root / name)
    home = root / "receipt-test"
    (home / "sessions").mkdir(parents=True)
    (home / ".codex-global-state.json").write_text(json.dumps({
        "electron-renderer-content-owner": "test",
        "electron-owner-atoms:test": {"desktop-last-route-v1": {"route": "/local/" + thread}},
    }))
    events = [
        {"type": "session_meta", "payload": {"id": thread}},
        {"type": "event_msg", "payload": {"type": "task_started", "turn_id": turn}},
        {"type": "event_msg", "payload": {"type": "task_complete", "turn_id": turn}},
    ]
    (home / "sessions" / (thread + ".jsonl")).write_text("".join(json.dumps(e) + "\n" for e in events))
    db = sqlite3.connect(home / "state_5.sqlite")
    try:
        db.execute("PRAGMA journal_mode=WAL")
        db.execute("CREATE TABLE thread_read_receipts(thread_id TEXT, first_unread_turn TEXT, last_published_turn TEXT)")
        db.executemany("INSERT INTO thread_read_receipts VALUES (?,?,?)", [(thread, None, turn), (turn, thread, thread)])
        db.commit()
        check = subprocess.run([root / "MiniLab.exe", "--smoke", "--receipt-test"], timeout=15)
        print((root / "test.txt").read_text(encoding="utf-8-sig"))
        check.check_returncode()
    finally:
        db.close()
