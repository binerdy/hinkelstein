const HOST = "io.github.binerdy.hinkelstein";
const PROBLEMS = {
  NotFound: "?",
  Refused: "",
  NotRunning: "off",
};

chrome.action.onClicked.addListener(async (tab) => {
  await showBadge(tab.id, "…");
  try {
    const page = new URL(tab.url);
    const answer = await chrome.runtime.sendNativeMessage(HOST, { page: page.origin });
    if (answer.problem) {
      await showBadge(tab.id, PROBLEMS[answer.problem] ?? "!");
      return;
    }

    await chrome.scripting.executeScript({
      target: { tabId: tab.id },
      func: fillLogin,
      args: [page.origin, answer.userName ?? "", answer.password ?? ""],
    });
    await showBadge(tab.id, "");
  } catch {
    await showBadge(tab.id, "!");
  }
});

function showBadge(tabId, text) {
  return chrome.action.setBadgeText({ tabId, text });
}

// Runs inside the page, only in its top frame.
function fillLogin(expectedOrigin, userName, password) {
  // The tab may have moved on to another site while the user was reaching for the YubiKey.
  if (location.origin !== expectedOrigin) {
    return;
  }

  const isUsable = (input) => input.offsetParent !== null && !input.disabled && !input.readOnly;
  const inputs = [...document.querySelectorAll("input")].filter(isUsable);
  const passwordInput = inputs.find((input) => input.type === "password");
  const candidates = inputs.filter((input) => ["text", "email", "tel", ""].includes(input.type));
  const before = passwordInput
    ? candidates.filter((input) => input.compareDocumentPosition(passwordInput) & Node.DOCUMENT_POSITION_FOLLOWING)
    : candidates;
  const userInput = candidates.find((input) => /username|email/.test(input.autocomplete)) ?? before.at(-1);

  // Frameworks such as React notice only values set through the original setter.
  const setValue = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value").set;
  for (const [input, value] of [[userInput, userName], [passwordInput, password]]) {
    if (input && value) {
      input.focus();
      setValue.call(input, value);
      input.dispatchEvent(new Event("input", { bubbles: true }));
      input.dispatchEvent(new Event("change", { bubbles: true }));
    }
  }
}
