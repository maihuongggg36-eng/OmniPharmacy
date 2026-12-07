/* =========================================================================
   HƯƠNG CAKE - STOREFRONT MOTION ENGINE (60FPS VANILLA JS)
   1. Page Entrance & Scroll Reveal (+ Count-up)
   2. Mouse Tracking (Subtle 3D Tilt & Cursor Spotlight on fine pointers)
   3. Universal Pastel Ripple & Micro-interactions (flyToCart / popHeart)
   ========================================================================= */
(function (window, document) {
    'use strict';

    if (window.__bakeryMotionLoaded) {
        return;
    }
    window.__bakeryMotionLoaded = true;

    const reduceMotionQuery = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)');
    const finePointerQuery = window.matchMedia && window.matchMedia('(hover: hover) and (pointer: fine)');

    const isReducedMotion = () => !!(reduceMotionQuery && reduceMotionQuery.matches);
    const hasFinePointer = () => !!(finePointerQuery && finePointerQuery.matches) && !isReducedMotion();

    if (!isReducedMotion()) {
        document.documentElement.classList.add('motion-enabled');
    }

    // =====================================================================
    // A. PAGE OPENING & SCROLL REVEAL ENGINE
    // =====================================================================
    let revealObserver = null;

    function parseCountSpec(el) {
        const rawTarget = (el.getAttribute('data-count-target') || el.textContent || '').trim();
        const suffixAttr = el.getAttribute('data-count-suffix');
        const match = rawTarget.match(/^([\d.,]+)\s*(.*)$/);
        if (!match) {
            return null;
        }
        const numericStr = match[1].replace(/\./g, '').replace(',', '.');
        const target = parseFloat(numericStr);
        if (!Number.isFinite(target)) {
            return null;
        }
        const decimals = (match[1].includes('.') && match[1].split('.')[1].length <= 2 && !match[1].includes(','))
            ? (target < 100 && match[1].split('.')[1].length <= 2 ? match[1].split('.')[1].length : 0)
            : (match[1].includes(',') ? match[1].split(',')[1].length : 0);

        return {
            target: target,
            decimals: decimals,
            suffix: suffixAttr !== null ? suffixAttr : (match[2] || '')
        };
    }

    function animateCountUp(el) {
        if (!el || el.dataset.countDone === '1') {
            return;
        }
        const spec = parseCountSpec(el);
        if (!spec) {
            return;
        }
        el.dataset.countDone = '1';

        if (isReducedMotion()) {
            el.textContent = formatCount(spec.target, spec.decimals) + spec.suffix;
            return;
        }

        const duration = 1150;
        const startTime = performance.now();

        function formatCount(val, decimals) {
            if (decimals > 0) {
                return val.toFixed(decimals);
            }
            return Math.round(val).toLocaleString('vi-VN');
        }

        function tick(now) {
            const elapsed = Math.min(1, (now - startTime) / duration);
            const eased = 1 - Math.pow(1 - elapsed, 3);
            const current = spec.target * eased;
            el.textContent = formatCount(current, spec.decimals) + spec.suffix;
            if (elapsed < 1) {
                window.requestAnimationFrame(tick);
            } else {
                el.textContent = formatCount(spec.target, spec.decimals) + spec.suffix;
            }
        }

        window.requestAnimationFrame(tick);
    }

    function revealElement(el) {
        if (!el) return;
        el.classList.add('is-revealed');
        if (el.classList.contains('count-up-num')) {
            animateCountUp(el);
        }
        el.querySelectorAll('.count-up-num').forEach(animateCountUp);
    }

    function observeReveals(root) {
        const scope = root && root.querySelectorAll ? root : document;
        const targets = scope.querySelectorAll('.reveal-on-scroll:not(.is-revealed), .count-up-num:not([data-count-done="1"])');

        if (targets.length === 0) {
            return;
        }

        if (isReducedMotion() || typeof window.IntersectionObserver !== 'function') {
            targets.forEach(revealElement);
            return;
        }

        if (!revealObserver) {
            revealObserver = new IntersectionObserver(function (entries) {
                entries.forEach(function (entry) {
                    if (entry.isIntersecting) {
                        revealElement(entry.target);
                        revealObserver.unobserve(entry.target);
                    }
                });
            }, {
                threshold: 0.1,
                rootMargin: '0px 0px -36px 0px'
            });
        }

        targets.forEach(function (el) {
            revealObserver.observe(el);
        });
    }

    function initPageReady() {
        window.requestAnimationFrame(function () {
            if (document.body) {
                document.body.classList.add('page-ready');
            }
        });
        observeReveals(document);
    }

    // =====================================================================
    // B. MOUSE TRACKING: 3D TILT & CURSOR SPOTLIGHT (DESKTOP FINE POINTER)
    // =====================================================================
    function initPointerEffects() {
        if (!hasFinePointer()) {
            return;
        }

        // Subtle 3D Tilt on [data-tilt]
        let activeTiltEl = null;
        let tiltRaf = 0;
        let lastTiltEvt = null;

        function updateTilt() {
            tiltRaf = 0;
            if (!activeTiltEl || !lastTiltEvt) return;
            const rect = activeTiltEl.getBoundingClientRect();
            if (!rect.width || !rect.height) return;

            const maxDeg = parseFloat(activeTiltEl.getAttribute('data-tilt-max')) || 3.8;
            const normX = (lastTiltEvt.clientX - rect.left) / rect.width - 0.5;
            const normY = (lastTiltEvt.clientY - rect.top) / rect.height - 0.5;

            const rotateY = (normX * maxDeg * 2).toFixed(2);
            const rotateX = (-normY * maxDeg * 2).toFixed(2);

            activeTiltEl.style.transform = `perspective(900px) rotateX(${rotateX}deg) rotateY(${rotateY}deg) translate3d(0, -2px, 0)`;
        }

        document.addEventListener('pointermove', function (e) {
            const tiltEl = e.target && e.target.closest ? e.target.closest('[data-tilt]') : null;
            if (activeTiltEl && activeTiltEl !== tiltEl) {
                activeTiltEl.style.transform = '';
                activeTiltEl = null;
            }
            if (tiltEl) {
                activeTiltEl = tiltEl;
                lastTiltEvt = e;
                if (!tiltRaf) {
                    tiltRaf = window.requestAnimationFrame(updateTilt);
                }
            }

            const spotEl = e.target && e.target.closest ? e.target.closest('[data-spotlight]') : null;
            if (spotEl) {
                const sRect = spotEl.getBoundingClientRect();
                const sx = Math.round(e.clientX - sRect.left);
                const sy = Math.round(e.clientY - sRect.top);
                spotEl.style.setProperty('--mouse-x', sx + 'px');
                spotEl.style.setProperty('--mouse-y', sy + 'px');
            }
        }, { passive: true });

        document.addEventListener('pointerout', function (e) {
            if (!activeTiltEl) return;
            if (!e.relatedTarget || !activeTiltEl.contains(e.relatedTarget)) {
                activeTiltEl.style.transform = '';
                activeTiltEl = null;
            }
        }, { passive: true });
    }

    // =====================================================================
    // C. UNIVERSAL BUTTON CLICK RIPPLE & MICRO-INTERACTIONS
    // =====================================================================
    const RIPPLE_SELECTOR = [
        'button',
        '.btn',
        'a.btn-cake-primary',
        'a.btn-cake-pill',
        'a.btn-hero-order',
        'a.btn-hero-story',
        'a.btn-banner-primary',
        '.cake-interactive-btn',
        '[role="button"]'
    ].join(', ');

    function isLightSurface(el) {
        const bg = window.getComputedStyle(el).backgroundColor;
        if (!bg || bg === 'transparent' || bg === 'rgba(0, 0, 0, 0)') {
            return true;
        }
        const m = bg.match(/rgba?\((\d+),\s*(\d+),\s*(\d+)/);
        if (!m) return false;
        const r = Number(m[1]), g = Number(m[2]), b = Number(m[3]);
        const luminance = (0.299 * r + 0.587 * g + 0.114 * b) / 255;
        return luminance > 0.72;
    }

    function ensureRippleLayer(host) {
        const computedPos = window.getComputedStyle(host).position;
        if (computedPos === 'static') {
            host.style.position = 'relative';
        }
        let layer = host.querySelector(':scope > .cake-ripple-layer');
        if (!layer) {
            layer = document.createElement('span');
            layer.className = 'cake-ripple-layer';
            layer.setAttribute('aria-hidden', 'true');
            host.insertBefore(layer, host.firstChild);
        }
        return layer;
    }

    function spawnRipple(host, clientX, clientY) {
        if (!host || isReducedMotion()) return;
        if (host.disabled || host.classList.contains('disabled') || host.classList.contains('btn-close') || host.hasAttribute('data-no-ripple')) {
            return;
        }

        const rect = host.getBoundingClientRect();
        if (!rect.width || !rect.height) return;

        const layer = ensureRippleLayer(host);
        const size = Math.max(rect.width, rect.height) * 1.15;
        const x = typeof clientX === 'number' ? clientX - rect.left : rect.width / 2;
        const y = typeof clientY === 'number' ? clientY - rect.top : rect.height / 2;

        const wave = document.createElement('span');
        wave.className = isLightSurface(host) ? 'cake-ripple-wave cake-ripple-wave--pink' : 'cake-ripple-wave';
        wave.style.width = size + 'px';
        wave.style.height = size + 'px';
        wave.style.left = x + 'px';
        wave.style.top = y + 'px';

        // Cap active waves inside the same button
        while (layer.children.length >= 3) {
            layer.removeChild(layer.firstChild);
        }
        layer.appendChild(wave);

        const cleanup = function () {
            if (wave.parentNode) {
                wave.parentNode.removeChild(wave);
            }
        };
        wave.addEventListener('animationend', cleanup, { once: true });
        window.setTimeout(cleanup, 680);
    }

    function initUniversalRipple() {
        document.addEventListener('pointerdown', function (e) {
            if (e.button !== undefined && e.button !== 0 && e.pointerType === 'mouse') {
                return;
            }
            const host = e.target && e.target.closest ? e.target.closest(RIPPLE_SELECTOR) : null;
            if (host) {
                spawnRipple(host, e.clientX, e.clientY);
            }
        }, { passive: true });

        document.addEventListener('keydown', function (e) {
            if (e.key !== 'Enter' && e.key !== ' ') return;
            const host = e.target && e.target.closest ? e.target.closest(RIPPLE_SELECTOR) : null;
            if (host) {
                spawnRipple(host);
            }
        }, { passive: true });
    }

    // =====================================================================
    // D. PUBLIC HELPERS: flyToCart & popHeart
    // =====================================================================
    function bounceBadge(badgeEl) {
        if (!badgeEl || isReducedMotion()) return;
        badgeEl.classList.remove('is-cart-bouncing');
        void badgeEl.offsetWidth;
        badgeEl.classList.add('is-cart-bouncing');
        badgeEl.addEventListener('animationend', function () {
            badgeEl.classList.remove('is-cart-bouncing');
        }, { once: true });
    }

    function flyToCart(sourceEl, targetBadgeEl) {
        const badge = targetBadgeEl || document.getElementById('cartCountBadge') || document.getElementById('cartDrawerBtn');
        if (!badge) return;

        if (!sourceEl || isReducedMotion()) {
            bounceBadge(badge);
            return;
        }

        const srcRect = sourceEl.getBoundingClientRect();
        const dstRect = badge.getBoundingClientRect();
        if (!srcRect.width || !dstRect.width) {
            bounceBadge(badge);
            return;
        }

        const startX = srcRect.left + srcRect.width / 2;
        const startY = srcRect.top + srcRect.height / 2;
        const deltaX = dstRect.left + dstRect.width / 2 - startX;
        const deltaY = dstRect.top + dstRect.height / 2 - startY;

        const dot = document.createElement('span');
        dot.className = 'cake-fly-dot';
        dot.style.left = startX + 'px';
        dot.style.top = startY + 'px';
        document.body.appendChild(dot);

        window.requestAnimationFrame(function () {
            dot.style.transform = `translate(calc(-50% + ${deltaX}px), calc(-50% + ${deltaY}px)) scale(0.45)`;
            dot.style.opacity = '0.2';
        });

        window.setTimeout(function () {
            if (dot.parentNode) dot.parentNode.removeChild(dot);
            bounceBadge(badge);
        }, 560);
    }

    function popHeart(heartBtn) {
        if (!heartBtn) return false;
        const liked = heartBtn.classList.toggle('is-liked');
        const icon = heartBtn.querySelector('i');
        if (icon) {
            icon.classList.toggle('bi-heart-fill', liked);
            icon.classList.toggle('bi-heart', !liked);
        }
        if (!isReducedMotion()) {
            heartBtn.classList.remove('is-heart-popping');
            void heartBtn.offsetWidth;
            heartBtn.classList.add('is-heart-popping');
            heartBtn.addEventListener('animationend', function () {
                heartBtn.classList.remove('is-heart-popping');
            }, { once: true });
        }
        return liked;
    }

    // Boot
    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initPageReady);
    } else {
        initPageReady();
    }
    initPointerEffects();
    initUniversalRipple();

    window.BakeryMotion = {
        observeReveals: observeReveals,
        spawnRipple: spawnRipple,
        flyToCart: flyToCart,
        popHeart: popHeart,
        bounceBadge: bounceBadge
    };
})(window, document);
