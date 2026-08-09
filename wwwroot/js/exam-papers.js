(() => {
  const rtlLanguages = new Set(["Urdu", "Arabic"]);

  const syncPaperLanguageUi = () => {
    const language = document.getElementById("Language");
    const direction = document.getElementById("TextDirection");
    const instructions = document.querySelector(".js-paper-instructions");
    if (!language || !direction) {
      return;
    }

    if (language.value !== "Mixed") {
      direction.value = rtlLanguages.has(language.value) ? "rtl" : "ltr";
    }

    if (instructions) {
      instructions.setAttribute("dir", direction.value || "ltr");
      instructions.setAttribute(
        "lang",
        language.value === "Arabic" ? "ar" : language.value === "Urdu" ? "ur" : "en"
      );
      instructions.classList.toggle("text-end", direction.value === "rtl");
      instructions.classList.toggle("text-start", direction.value !== "rtl");
    }
  };

  document.getElementById("Language")?.addEventListener("change", syncPaperLanguageUi);
  document.getElementById("TextDirection")?.addEventListener("change", syncPaperLanguageUi);
  syncPaperLanguageUi();

  document.querySelectorAll(".js-toggle-section-edit").forEach((button) => {
    button.addEventListener("click", () => {
      const sectionId = button.getAttribute("data-section-id");
      const form = document.querySelector(`.js-section-edit-form[data-section-id="${sectionId}"]`);
      form?.classList.toggle("d-none");
    });
  });

  document.querySelectorAll(".js-cancel-section-edit").forEach((button) => {
    button.addEventListener("click", () => {
      const sectionId = button.getAttribute("data-section-id");
      const form = document.querySelector(`.js-section-edit-form[data-section-id="${sectionId}"]`);
      form?.classList.add("d-none");
    });
  });

  const toggleMcqFields = (form) => {
    const select = form.querySelector(".js-question-type");
    const optionsPanel = form.querySelector(".js-mcq-options");
    const displayTypePanel = form.querySelector(".js-mcq-display-type");
    if (!select) {
      return;
    }

    const show = select.value === "MultipleChoice";

    if (optionsPanel) {
      optionsPanel.classList.toggle("d-none", !show);
      optionsPanel.querySelectorAll('input[type="text"]').forEach((input) => {
        input.disabled = !show;
      });
      optionsPanel.querySelectorAll('input[type="radio"]').forEach((input) => {
        input.disabled = !show;
      });
    }

    if (displayTypePanel) {
      displayTypePanel.classList.toggle("d-none", !show);
      displayTypePanel.querySelectorAll("select").forEach((displaySelect) => {
        displaySelect.disabled = !show;
      });
    }
  };

  document.querySelectorAll(".js-question-form").forEach((form) => {
    const select = form.querySelector(".js-question-type");
    if (!select) {
      return;
    }

    select.addEventListener("change", () => toggleMcqFields(form));
    toggleMcqFields(form);
  });
})();
