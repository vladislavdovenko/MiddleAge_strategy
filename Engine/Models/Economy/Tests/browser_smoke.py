"""Optional end-to-end test of the published Windows app. Requires Playwright and Edge."""
import subprocess
import sys
import json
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
            page.locator("#cycles").click()
            page.locator("#f-duration0").fill("5")
            page.locator("#apply").click()
            expect(page.locator("#modal")).not_to_be_visible()
            page.locator("#step").click()
            expect(page.locator("#clock")).to_contain_text("06:00")
            page.locator('#outline [data-select="town"]').click()
            expect(page.locator("#inspect")).to_contain_text("через 4 год")
            page.locator('[data-pane="ships"]').click()
            expect(page.locator("#ledger")).to_contain_text("Доставка")
            page.locator("#new").click()
            expect(page.locator("g.node")).to_have_count(0)
            for number, kind in enumerate(("village", "estate"), start=1):
                page.locator("#kind").select_option(kind)
                page.locator("#add").click()
                if kind == "village":
                    page.locator("summary").filter(has_text="Календар полів").click()
                    page.locator("#localCalendar").check()
                    page.locator("#f-period").fill("16")
                    page.locator("#f-sowDays").fill("1, 9")
                    page.locator("#f-harvestDays").fill("6, 15")
                page.locator("#apply").click()
                expect(page.locator("g.node")).to_have_count(number)
                if kind == "village":
                    expect(page.locator("#inspect")).to_contain_text("через 144 год")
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
            page.goto(base + "/objects.html")
            page.set_default_timeout(8000)
            expect(page.locator("#totals")).to_contain_text("5,103")
            expect(page.locator("#p-food")).to_have_value("28")
            expect(page.locator("#plot path")).not_to_have_count(0)
            page.screenshot(path="observations/household.png",full_page=True)
            page.locator("#duration").select_option("7")
            expect(page.locator("#reading")).to_have_text("35")
            page.locator("#pin").click()
            page.locator("#p-tools").fill("0")
            expect(page.locator("#reading")).to_have_text("28")
            page.locator('[data-view="compare"]').click()
            expect(page.locator("#body")).to_contain_text("-7")
            page.locator("#restoreA").click()
            expect(page.locator("#reading")).to_have_text("35")
            page.locator("#begin").click()
            page.locator("#step").click()
            expect(page.locator("#clock")).to_contain_text("6 год")
            page.locator("#cycle").click()
            page.locator("#linked").click()
            expect(page.locator("#context")).to_contain_text("обидва шаблони")
            page.locator("#p-water").fill("80")
            expect(page.locator("#report")).to_have_attribute("aria-busy","false")
            page.locator("#rules").click()
            page.locator("#curve").select_option("Linear")
            page.locator("#tax").select_option("AfterSeed")
            page.locator("#allowSlaughter").uncheck()
            page.locator("#apply").click()
            expect(page.locator("#report")).to_have_attribute("aria-busy","false")
            page.locator('[data-level="village"]').click()
            expect(page.locator("#p-count")).to_have_value("10")
            page.locator("#prices").click()
            page.locator("#d-ask0").fill("2")
            page.locator("#apply").click()
            expect(page.locator("#report")).to_have_attribute("aria-busy","false")
            page.screenshot(path="observations/village.png",full_page=True)
            page.locator('[data-level="manor"]').click()
            expect(page.locator("#totals")).to_contain_text("Отримана рента")
            page.locator("#alone").click()
            expect(page.locator("#reading")).to_have_text("0")
            page.locator("#p-rentSources").check()
            expect(page.locator("#context")).to_contain_text("Села збирають")
            page.locator('[data-view="log"]').click()
            expect(page.locator("#body")).to_contain_text("Отримано ренту")
            expect(page.locator("#error")).not_to_be_visible()
            with page.expect_download() as download:
                page.locator("#csv").click()
            assert "Година" in download.value.path().read_text(encoding="utf-8")
            with page.expect_download() as saved:
                page.locator("#save").click()
            profile=json.loads(saved.value.path().read_text(encoding="utf-8"))
            assert profile["format"]=="economy.model" and "scenario" not in profile
            assert profile["catalog"]["rules"]["farm"]["toolCurve"]=="Linear"
            assert not profile["catalog"]["rules"]["farm"]["allowSlaughter"]
            page.locator('[data-level="household"]').click()
            expect(page.locator("#p-water")).to_have_value("80")
            page.locator("#file").set_input_files(saved.value.path())
            expect(page.locator("#context")).to_contain_text("Села збирають")
            with page.expect_popup() as popup:
                page.locator("#world").click()
            editor=popup.value
            expect(editor.locator("g.node")).to_have_count(2)
            editor.locator("#preset").select_option("0")
            expect(editor.locator("g.node")).to_have_count(4)
            editor.locator("#profileFile").set_input_files(saved.value.path())
            editor.locator("#modelFields").check()
            editor.locator("#apply").click()
            expect(editor.locator("#message")).to_contain_text("Застосовано модель")
            editor.locator("#kind").select_option("village")
            editor.locator("#add").click()
            expect(editor.locator("#f-count")).to_have_value("10")
            expect(editor.locator("#f-water")).to_have_value("0.8")
            editor.locator("#close").click()
            expect(editor.locator("#worldName")).to_contain_text(profile["name"])
            with editor.expect_popup(timeout=8000) as reopened:
                editor.locator("#study").click()
            expect(reopened.value.locator("#worldName")).to_contain_text("Долина")
            expect(reopened.value.locator("#p-water")).to_have_value("80")
            editor.locator("#step").click()
            expect(editor.locator("#clock")).to_contain_text("06:00")
            page.set_viewport_size({"width": 1366, "height": 768})
            page.screenshot(path="observations/manor.png",full_page=True)
            assert not errors, errors
            browser.close()
    finally:
        host.terminate()
