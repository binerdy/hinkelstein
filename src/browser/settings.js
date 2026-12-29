const everywhere = { origins: ["https://*/*"] };
const box = document.getElementById("passkeys");
document.getElementById("title").textContent = chrome.i18n.getMessage("passkeys");
document.getElementById("help").textContent = chrome.i18n.getMessage("passkeysHelp");

box.addEventListener("change", async () => {
  box.checked = box.checked ? await chrome.permissions.request(everywhere) : !(await chrome.permissions.remove(everywhere));
});

chrome.permissions.contains(everywhere).then((isAllowed) => {
  box.checked = isAllowed;
});
