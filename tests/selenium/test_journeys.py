import pytest
from selenium.webdriver.common.by import By
from selenium.webdriver.common.keys import Keys

from conftest import REVEALING, wait

PAGES = {"/worklist": "Open loops", "/care": "Care desk", "/simulator": "basic phone", "/helper": "Ask your clinic", "/scribe": "Consult scribe", "/ai": "AI ledger"}


@pytest.mark.regression
@pytest.mark.parametrize("path", PAGES)
def test_page_renders_a_full_screen_of_synthetic_data(browser, path):
    d = browser(path)
    body = d.find_element(By.TAG_NAME, "body")
    wait(d, lambda _: PAGES[path] in body.text)
    assert "synthetic" in body.text.lower()
    assert len(body.text.split()) > 80, "a page with this little text is a blank screen"
    assert not [e["message"] for e in d.get_log("browser") if e["level"] == "SEVERE" and "favicon" not in e["message"]], "a clean console"


@pytest.mark.regression
def test_ussd_menu_reaches_the_next_visit_without_naming_a_condition(browser):
    d = browser("/simulator")
    phone = d.find_element(By.ID, "phone")
    phone.clear()
    phone.send_keys("0700000102", Keys.TAB)
    d.find_element(By.ID, "dial").click()
    screen = d.find_element(By.ID, "ussdText")
    wait(d, lambda _: "1" in screen.text)
    menu = screen.text
    d.find_element(By.ID, "ussdIn").send_keys("1")
    d.find_element(By.ID, "ussdSend").click()
    wait(d, lambda _: screen.text and screen.text != menu)
    for shown in (menu, screen.text):
        assert not REVEALING.search(shown), shown
    assert ": -" not in screen.text, "EC-MSG-24: no visit booked must offer days, not a blank date"


def test_worklist_nurse_filter_hides_every_card_without_a_nurse_loop(browser):
    d = browser("/worklist")
    chip = d.find_element(By.CSS_SELECTOR, '[data-f="Nurse"]')
    chip.click()
    assert chip.get_attribute("aria-pressed") == "true"
    for card in d.find_elements(By.CSS_SELECTOR, "[data-owners]"):
        shown = "hide" not in card.get_attribute("class").split()
        assert shown == ("Nurse" in card.get_attribute("data-owners").split())


def test_a_danger_sign_typed_with_the_keyboard_shows_the_emergency_numbers(browser):
    d = browser("/helper")
    box = d.find_element(By.CSS_SELECTOR, '[aria-label="Your question"]')
    box.send_keys("I have chest pain and I cannot breathe", Keys.ENTER)
    emergency = wait(d, lambda x: x.find_elements(By.CSS_SELECTOR, ".msg.emergency"))[0]
    assert emergency.find_element(By.TAG_NAME, "b").text.strip()[:1].isdigit(), "the pack's emergency number leads the answer"
