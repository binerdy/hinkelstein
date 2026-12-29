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
    const answer = await askHinkelstein({ page: page.origin });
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

// Content scripts for passkeys exist only as long as the user allows them in the settings of the extension.
async function updatePasskeys() {
  const isAllowed = await chrome.permissions.contains({ origins: ["https://*/*"] });
  const registered = await chrome.scripting.getRegisteredContentScripts();
  if (registered.length > 0) {
    await chrome.scripting.unregisterContentScripts();
  }

  if (isAllowed) {
    const everywhere = { matches: ["https://*/*"], runAt: "document_start" };
    await chrome.scripting.registerContentScripts([
      { ...everywhere, id: "bridge", js: ["passkeys-bridge.js"], world: "ISOLATED" },
      { ...everywhere, id: "page", js: ["passkeys-page.js"], world: "MAIN" },
    ]);
  }
}

chrome.runtime.onInstalled.addListener(updatePasskeys);
chrome.permissions.onAdded.addListener(updatePasskeys);
chrome.permissions.onRemoved.addListener(updatePasskeys);

chrome.runtime.onMessage.addListener(({ kind, options }, sender, reply) => {
  if (sender.id !== chrome.runtime.id || sender.frameId !== 0) {
    return false;
  }

  askHinkelstein({ page: new URL(sender.url).origin, passkey: kind, options }).then(reply, () => reply({ problem: "NotRunning" }));
  return true;
});

// An open connection keeps the browser from stopping this script while the user looks for the YubiKey.
function askHinkelstein(question) {
  return new Promise((resolve, reject) => {
    const connection = chrome.runtime.connectNative(HOST);
    connection.onMessage.addListener(resolve);
    connection.onDisconnect.addListener(() => reject(new Error(chrome.runtime.lastError?.message)));
    connection.postMessage(question);
  });
}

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
