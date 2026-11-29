// The app colour chosen in Settings. Green is the default and comes from css/native.css.
// Another colour turns the tint of every surface (--tint-h, --tint-k) and sets a main colour
// that stays readable in the light and in the dark theme. Saved on this device only.
(function () {
    var key = "lifeos-color";
    var root = document.documentElement;
    var names = ["--tint-h", "--tint-k", "--lo-primary", "--lo-primary-hover", "--lo-on-primary", "--lo-accent"];

    function saved() {
        try { var v = localStorage.getItem(key); return /^#[0-9a-f]{6}$/i.test(v || "") ? v : ""; } catch (e) { return ""; }
    }
    function toHsl(hex) {
        var r = parseInt(hex.substr(1, 2), 16) / 255, g = parseInt(hex.substr(3, 2), 16) / 255, b = parseInt(hex.substr(5, 2), 16) / 255;
        var max = Math.max(r, g, b), min = Math.min(r, g, b), l = (max + min) / 2, d = max - min, h = 0, s = 0;
        if (d) {
            s = d / (1 - Math.abs(2 * l - 1));
            h = max === r ? ((g - b) / d) % 6 : max === g ? (b - r) / d + 2 : (r - g) / d + 4;
            h = (h * 60 + 360) % 360;
        }
        return [Math.round(h), Math.round(s * 100), Math.round(l * 100)];
    }
    // Relative brightness (WCAG) of an hsl colour, for the contrast checks.
    function light(h, s, l) {
        s /= 100; l /= 100;
        function part(n) {
            var k = (n + h / 30) % 12, c = l - s * Math.min(l, 1 - l) * Math.max(-1, Math.min(k - 3, 9 - k, 1));
            return c <= 0.03928 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * part(0) + 0.7152 * part(8) + 0.0722 * part(4);
    }
    function contrast(a, b) { return (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05); }
    function css(h, s, l) { return "hsl(" + h + ", " + s + "%, " + l + "%)"; }

    function apply() {
        var hex = saved();
        if (!hex) { names.forEach(function (n) { root.style.removeProperty(n); }); return; }
        var c = toHsl(hex), h = c[0], s = c[1], k = Math.min(1, s / 50);
        var dark = root.dataset.theme !== "light";
        var l, onColor, hover;
        if (dark) {
            // Light enough to read on the dark cards.
            var card = light(h, Math.round(20 * k), 9);
            l = Math.max(55, Math.min(c[2], 72));
            while (l < 92 && contrast(light(h, s, l), card) < 5) l++;
            onColor = css(h, Math.round(60 * k), 7);
            if (contrast(light(h, s, l), light(h, Math.round(60 * k), 7)) < 4.5) onColor = "#ffffff";
            hover = css(h, s, Math.min(l + 8, 94));
        } else {
            // Dark enough for white text on buttons and for links on white.
            l = Math.min(c[2], 45);
            while (l > 12 && contrast(light(h, s, l), 1) < 5.2) l--;
            onColor = "#ffffff";
            hover = css(h, s, Math.max(l - 7, 8));
        }
        root.style.setProperty("--tint-h", h);
        root.style.setProperty("--tint-k", k.toFixed(2));
        root.style.setProperty("--lo-primary", css(h, s, l));
        root.style.setProperty("--lo-accent", css(h, s, l));
        root.style.setProperty("--lo-primary-hover", hover);
        root.style.setProperty("--lo-on-primary", onColor);
    }

    apply();
    // The readable shade differs between light and dark, so follow the theme.
    new MutationObserver(apply).observe(root, { attributes: true, attributeFilter: ["data-theme"] });

    window.lifeosColor = {
        get: saved,
        // "#rrggbb", or "" for the default green.
        set: function (hex) {
            try { if (hex) localStorage.setItem(key, hex); else localStorage.removeItem(key); } catch (e) { }
            apply();
        }
    };
})();
