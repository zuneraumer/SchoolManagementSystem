(() => {
  const shell = document.querySelector(".app-shell");
  const openBtn = document.getElementById("sidebarOpen");
  const closeBtn = document.getElementById("sidebarClose");
  const backdrop = document.getElementById("sidebarBackdrop");

  if (!shell) {
    return;
  }

  const openSidebar = () => shell.classList.add("sidebar-open");
  const closeSidebar = () => shell.classList.remove("sidebar-open");

  openBtn?.addEventListener("click", openSidebar);
  closeBtn?.addEventListener("click", closeSidebar);
  backdrop?.addEventListener("click", closeSidebar);

  window.addEventListener("keydown", (event) => {
    if (event.key === "Escape") {
      closeSidebar();
    }
  });
})();
