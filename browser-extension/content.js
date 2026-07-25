(() => {
  const params = new URLSearchParams(location.search);
  if (!location.href.includes("blocked.html")) {
    return;
  }
  document.documentElement.innerHTML = `
    <head><title>专注中</title></head>
    <body style="font-family: system-ui, sans-serif; margin: 48px; color: #111827;">
      <h1>专注中，已拦截 ${params.get("domain") || "该网站"}</h1>
      <p>回到你的考研任务。需要解锁时，请在桌面端输入密码结束专注。</p>
    </body>`;
})();

