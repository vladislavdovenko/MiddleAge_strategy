"""Optional end-to-end test of the published Windows app. Requires Playwright and Edge."""
import subprocess
import sys
import time
import urllib.request
from pathlib import Path
from playwright.sync_api import sync_playwright, expect

base = "http://127.0.0.1:48329"
with subprocess.Popen([str(Path(sys.argv[1]).absolute()), "--no-browser", "--port", "48329"]) as host:
    try:
        for _ in range(50):
            try:
                with urllib.request.urlopen(base, timeout=1) as response:
                    assert response.status == 200
                break
            except OSError:
                time.sleep(.25)
        with sync_playwright() as p:
            browser = p.chromium.launch(channel="msedge")
            page = browser.new_page(viewport={"width": 1440, "height": 960})
            errors = []
            page.on("pageerror", lambda err: errors.append(str(err)))
            page.on("dialog", lambda dialog: dialog.accept("Demo") if dialog.type == "prompt" else dialog.accept())
            page.goto(base)
            expect(page.locator("g.node")).to_have_count(4)
            page.locator("#step").click()
            expect(page.locator("#clock")).to_contain_text("06:00")
            page.locator('[data-pane="ships"]').click()
            expect(page.locator("#ledger")).to_contain_text("Доставка")
            page.locator("#new").click()
            expect(page.locator("g.node")).to_have_count(0)
            for number, kind in enumerate(("village", "estate"), start=1):
                page.locator("#kind").select_option(kind)
                page.locator("#add").click()
                page.locator("#apply").click()
                expect(page.locator("g.node")).to_have_count(number)
            for layer in ("ownership", "trade", "roads"):
                page.locator(f'[data-layer="{layer}"]').click()
                page.locator("#link").click()
                page.locator('[data-node="s1"]').click()
                page.locator('[data-node="s2"]').click()
                page.locator("#apply").click()
                expect(page.locator("#modal")).not_to_be_visible()
                expect(page.locator("g.edge")).to_have_count(1)
            page.locator("#cycle").click()
            expect(page.locator("#clock")).to_contain_text("День 8")
            assert not errors, errors
            browser.close()
    finally:
        host.terminate()
