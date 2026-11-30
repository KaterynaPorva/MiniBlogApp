// MiniBlog: перемикач теми та кнопка «нагору».
document.addEventListener("DOMContentLoaded", function () {
    // --- Тема (світла / темна), вибір зберігається в localStorage ---
    var root = document.documentElement;
    var toggle = document.getElementById("theme-toggle");

    function renderThemeIcon() {
        if (!toggle) return;
        var dark = root.getAttribute("data-bs-theme") === "dark";
        toggle.innerHTML = dark ? "☀️" : "🌙";
        toggle.title = dark ? "Увімкнути світлу тему" : "Увімкнути темну тему";
    }

    if (toggle) {
        toggle.addEventListener("click", function () {
            var next = root.getAttribute("data-bs-theme") === "dark" ? "light" : "dark";
            root.setAttribute("data-bs-theme", next);
            localStorage.setItem("theme", next);
            renderThemeIcon();
        });
    }
    renderThemeIcon();

    // --- Кнопка «нагору» ---
    var scrollTop = document.getElementById("btn-scroll-top");
    if (scrollTop) {
        var onScroll = function () {
            scrollTop.classList.toggle("visible", window.scrollY > 400);
        };
        window.addEventListener("scroll", onScroll, { passive: true });
        onScroll();
        scrollTop.addEventListener("click", function () {
            window.scrollTo({ top: 0, behavior: "smooth" });
        });
    }

    // --- Затемнення внизу прев'ю лише для довгих постів ---
    function markClamped() {
        document.querySelectorAll(".mb-excerpt").forEach(function (el) {
            el.classList.toggle("mb-clamped", el.scrollHeight > el.clientHeight + 2);
        });
    }
    markClamped();
    window.addEventListener("load", markClamped); // після шрифтів і формул KaTeX
    window.addEventListener("resize", markClamped);

    // --- Згортання/розгортання форм відповіді на коментар ---
    document.querySelectorAll("[data-reply-toggle]").forEach(function (button) {
        button.addEventListener("click", function () {
            var form = document.getElementById(button.getAttribute("data-reply-toggle"));
            if (!form) return;
            form.hidden = !form.hidden;
            button.setAttribute("aria-expanded", String(!form.hidden));
            if (!form.hidden) {
                var textarea = form.querySelector("textarea");
                if (textarea) textarea.focus();
            }
        });
    });
});
