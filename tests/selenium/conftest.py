import os, re, time
from pathlib import Path

import pytest
from selenium import webdriver
from selenium.webdriver.support.ui import WebDriverWait

BASE_URL = os.environ.get("BASE_URL", "http://localhost:8080")
RESULTS = Path(__file__).parent / "results"
REVEALING = re.compile(r"\b(HIV|ARVs?|viral load|VVU|UKIMWI|CCC|comprehensive care|diabetes|hypertension|tuberculosis|TB)\b", re.I)


@pytest.fixture(scope="session")
def driver():
    options = webdriver.ChromeOptions()
    if os.environ.get("CHROME"):
        options.binary_location = os.environ["CHROME"]
    options.set_capability("goog:loggingPrefs", {"browser": "SEVERE"})
    for arg in ("--headless=new", "--no-sandbox", "--window-size=1360,860"):
        options.add_argument(arg)
    d = webdriver.Chrome(options=options)
    yield d
    d.quit()


@pytest.fixture
def browser(driver, request):
    """Opens gateway pages, waiting out the gateway's 100-a-minute limit if an earlier suite spent it."""
    def open_page(path):
        for _ in range(3):
            driver.get(BASE_URL + path)
            if "Too Many Requests" not in driver.page_source[:400]:
                return driver
            time.sleep(61)
            driver.get_log("browser")  # drop the refused load so the console checks judge the retry only
        raise AssertionError(f"{path} stayed rate limited")
    yield open_page
    RESULTS.mkdir(exist_ok=True)
    driver.save_screenshot(str(RESULTS / (request.node.name.replace("/", "") + ".png")))


def wait(driver, condition, seconds=10):
    return WebDriverWait(driver, seconds).until(condition)
