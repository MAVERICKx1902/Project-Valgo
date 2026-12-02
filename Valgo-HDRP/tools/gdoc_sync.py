import json
import os
import sys
import urllib.request
from datetime import datetime

PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
SYNC_FILE = os.path.join(PROJECT_ROOT, "PROJECT_BOP_SYNC.md")


def sync_update(message_text: str):
    timestamp = datetime.now().strftime("%Y-%m-%d %H:%M")
    block = f"\n=== [AGY REPLY | {timestamp}] ===\n{message_text.strip()}\n=== [END AGY REPLY] ===\n"

    with open(SYNC_FILE, "a", encoding="utf-8") as f:
        f.write(block)
    print(f"[Project BOP] Appended update to {SYNC_FILE}")

    webhook = os.environ.get("BOP_GDOC_WEBHOOK", "").strip()
    token = os.environ.get("BOP_GDOC_TOKEN", "").strip()
    if webhook and token:
        payload = json.dumps({"token": token, "text": block}).encode("utf-8")
        req = urllib.request.Request(webhook, data=payload, headers={"Content-Type": "application/json"})
        with urllib.request.urlopen(req, timeout=15) as resp:
            print(f"[Project BOP] Google Doc webhook response: {resp.read().decode('utf-8')}")
    else:
        print("[Project BOP] BOP_GDOC_WEBHOOK/BOP_GDOC_TOKEN not set; wrote locally to PROJECT_BOP_SYNC.md.")


if __name__ == "__main__":
    msg = " ".join(sys.argv[1:]) if len(sys.argv) > 1 else "Project BOP sync check."
    sync_update(msg)
