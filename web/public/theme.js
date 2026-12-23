// Apply the saved theme before first paint (AppLayout owns the toggle). A file of its own, loaded without defer,
// because the Content-Security-Policy in _headers allows no inline scripts.
try {
  var theme = localStorage.getItem('yuzuy.theme');
  if (theme === 'dark' || theme === 'light') document.documentElement.setAttribute('data-theme', theme);
} catch (e) {}
