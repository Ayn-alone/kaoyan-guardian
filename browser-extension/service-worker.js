const BRIDGE = "http://127.0.0.1:43157";

async function getRules() {
  try {
    const response = await fetch(`${BRIDGE}/rules`, { cache: "no-store" });
    return await response.json();
  } catch {
    return { focusActive: false, rules: [] };
  }
}

function categorize(url) {
  const value = `${url.hostname} ${url.href}`.toLowerCase();
  if (value.includes("bilibili.com/video/bv1qg41197e4")) {
    return "学习";
  }
  if (value.includes("chatgpt.com") || value.includes("openai.com") || value.includes("gemini.google.com")) {
    return "AI问答";
  }
  if (value.includes("sr.mihoyo.com") || value.includes("steam") || value.includes("mihoyo") || value.includes("hoyoverse")) {
    return "游戏";
  }
  if (value.includes("bilibili.com") || value.includes("youtube.com") || value.includes("douyin.com")) {
    return "视频娱乐";
  }
  if (value.includes("live") || value.includes("douyu") || value.includes("huya")) {
    return "直播";
  }
  return "";
}

function wildcardToRegExp(pattern) {
  const escaped = pattern.replace(/[.+?^${}()|[\]\\]/g, "\\$&").replace(/\*/g, ".*");
  return new RegExp(`^${escaped}$`, "i");
}

function matchesRule(rule, url, category) {
  const pattern = rule.pattern || "";
  switch (rule.patternKind) {
    case "Domain":
      return url.hostname === pattern || url.hostname.endsWith(`.${pattern}`);
    case "UrlPrefix":
      return url.href.toLowerCase().startsWith(pattern.toLowerCase());
    case "UrlWildcard":
      return wildcardToRegExp(pattern).test(url.href);
    case "Category":
      return category && category === pattern;
    default:
      return false;
  }
}

function decide(rulesPayload, url) {
  const category = categorize(url);
  const activeRules = (rulesPayload.rules || [])
    .filter(rule => rule.targetKind !== "Process")
    .filter(rule => rule.scheduleScope === "AllDay" || rulesPayload.focusActive)
    .filter(rule => matchesRule(rule, url, category))
    .sort((a, b) => (b.priority || 0) - (a.priority || 0));

  if (activeRules.length === 0) {
    return { blocked: false, category };
  }

  const top = activeRules[0];
  return {
    blocked: top.action === "Block",
    category,
    rule: top
  };
}

async function report(tab, eventType = "browser-tab") {
  if (!tab || !tab.url || tab.url.startsWith("chrome://") || tab.url.startsWith("edge://")) {
    return;
  }

  let url;
  try {
    url = new URL(tab.url);
  } catch {
    return;
  }

  try {
    await fetch(`${BRIDGE}/activity`, {
      method: "POST",
      headers: { "content-type": "application/json" },
      body: JSON.stringify({
        eventType,
        browser: "chrome-edge",
        url: url.href,
        domain: url.hostname,
        category: categorize(url),
        title: tab.title || "",
        durationSeconds: 5
      })
    });
  } catch {
    // The desktop app may be closed; keep the extension quiet.
  }
}

async function enforce(tabId, urlText) {
  if (!urlText || urlText.startsWith(chrome.runtime.getURL("blocked.html"))) {
    return;
  }

  let url;
  try {
    url = new URL(urlText);
  } catch {
    return;
  }

  const payload = await getRules();
  const decision = decide(payload, url);
  if (!decision.blocked) {
    return;
  }

  await report({ url: url.href, title: `Blocked: ${url.hostname}` }, "blocked-website");
  const reason = encodeURIComponent(decision.rule?.note || decision.rule?.pattern || url.hostname);
  chrome.tabs.update(tabId, {
    url: chrome.runtime.getURL(`blocked.html?domain=${encodeURIComponent(url.hostname)}&scope=${encodeURIComponent(decision.rule?.scheduleScope || "")}&reason=${reason}`)
  });
}

chrome.tabs.onActivated.addListener(async ({ tabId }) => {
  const tab = await chrome.tabs.get(tabId);
  await report(tab);
  await enforce(tabId, tab.url);
});

chrome.tabs.onUpdated.addListener(async (tabId, changeInfo, tab) => {
  if (changeInfo.status === "complete") {
    await report(tab);
  }
  if (changeInfo.url) {
    await enforce(tabId, changeInfo.url);
  }
});

setInterval(async () => {
  const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
  await report(tab);
  if (tab) {
    await enforce(tab.id, tab.url);
  }
}, 5000);
