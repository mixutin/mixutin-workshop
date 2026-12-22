// Swaps a video's picture for the real player when it's pressed. Without this script the link opens the video on its own site.
document.addEventListener("click", (e) => {
  const a = e.target.closest("a[data-embed]"); if (!a || e.ctrlKey || e.metaKey || e.shiftKey) return; e.preventDefault();
  const f = document.createElement("iframe"); f.src = a.dataset.embed; f.title = a.dataset.title; f.allow = "autoplay; encrypted-media; fullscreen; picture-in-picture"; f.allowFullscreen = true; f.referrerPolicy = "strict-origin-when-cross-origin"; f.className = "player"; a.replaceWith(f); f.focus();
});
