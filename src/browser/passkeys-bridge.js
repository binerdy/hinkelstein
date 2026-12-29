// Carries wishes from the page to the extension. The extension finds out by itself which page it is.
window.addEventListener("message", async ({ source, data }) => {
  if (source !== window || typeof data?.hinkelsteinWish !== "string") {
    return;
  }

  // Otherwise any page could bring Hinkelstein to the front without a click.
  let answer = { problem: "NotRunning" };
  try {
    answer = navigator.userActivation.isActive ? await chrome.runtime.sendMessage({ kind: String(data.kind), options: String(data.options) }) : answer;
  } catch {
    // Hinkelstein or the extension is gone, and the browser takes over.
  }

  window.postMessage({ hinkelsteinAnswer: data.hinkelsteinWish, answer }, location.origin);
});
