// Runs before the first paint, so a saved theme does not flash. A separate file because the
// content security policy forbids inline scripts.
(function () {
  var saved = localStorage.getItem('nexus-theme');
  var dark = saved === 'dark' || (saved !== 'light' && matchMedia('(prefers-color-scheme: dark)').matches);
  document.documentElement.dataset.theme = dark ? 'dark' : 'light';
})();
