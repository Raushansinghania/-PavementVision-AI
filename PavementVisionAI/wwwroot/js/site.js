// PavementVision AI Global UI Interactions
document.addEventListener("DOMContentLoaded", function () {
    const sidebarToggle = document.getElementById("sidebarToggleBtn");
    if (sidebarToggle) {
        sidebarToggle.addEventListener("click", function () {
            if (window.innerWidth < 992) {
                document.body.classList.toggle("sidebar-mobile-open");
            } else {
                document.body.classList.toggle("sidebar-collapsed");
                localStorage.setItem("pv_sidebar_collapsed", document.body.classList.contains("sidebar-collapsed") ? "1" : "0");
            }
        });

        if (window.innerWidth >= 992 && localStorage.getItem("pv_sidebar_collapsed") === "1") {
            document.body.classList.add("sidebar-collapsed");
        }
    }

    // Loading overlay for heavy AI analysis & report forms
    document.querySelectorAll("form[data-loading='true']").forEach(function (form) {
        form.addEventListener("submit", function () {
            const overlay = document.getElementById("pvLoadingOverlay");
            const msgEl = document.getElementById("pvLoadingMessage");
            if (overlay) {
                if (msgEl && form.dataset.loadingText) {
                    msgEl.textContent = form.dataset.loadingText;
                }
                overlay.classList.add("show");
            }
        });
    });

    // Poll unread notification badge count if authenticated
    const badge = document.getElementById("navUnreadBadge");
    const sideBadge = document.getElementById("sidebarUnreadBadge");
    if (badge || sideBadge) {
        fetch("/Notifications/UnreadCount")
            .then(r => r.ok ? r.json() : null)
            .then(data => {
                if (!data) return;
                const count = data.count || 0;
                [badge, sideBadge].forEach(el => {
                    if (!el) return;
                    if (count > 0) {
                        el.textContent = count > 99 ? "99+" : count;
                        el.classList.remove("d-none");
                    } else {
                        el.classList.add("d-none");
                    }
                });
            })
            .catch(() => { });
    }
});
