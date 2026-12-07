(function (global) {
    'use strict';

    function clamp(val, min, max) {
        return Math.max(min, Math.min(max, val));
    }

    function init(opts) {
        const stage = document.getElementById(opts.stageId || 'medicineImgPreviewContainer');
        const img = document.getElementById(opts.imgId || 'medicineImgPreview');
        const resizeHandle = document.getElementById(opts.resizeHandleId || 'cakeFrameResizeHandle');
        const fileInput = document.getElementById(opts.fileInputId || 'imageFileInput');
        const urlInput = document.getElementById(opts.urlInputId || 'imageUrlInput');
        const removeInput = document.getElementById(opts.removeInputId || 'removeImageInput');
        const croppedInput = document.getElementById(opts.croppedInputId || 'croppedImageData');
        const form = document.getElementById(opts.formId || 'medicineEditForm');
        const sizeBadge = document.getElementById(opts.sizeBadgeId || 'imgSizeBadge');
        const zoomBadge = document.getElementById(opts.zoomBadgeId || 'cakeFrameZoomBadge');
        const fitBtn = document.getElementById(opts.fitBtnId || 'cakeFrameFitBtn');

        if (!stage || !img) return null;

        const defaultImg = opts.defaultImg || '/images/medicines/medicine-default.svg';
        const state = {
            panX: 0,
            panY: 0,
            zoom: 1,
            fitMode: 'cover', // 'cover' | 'contain'
            frameHeight: 240,
            hasEdited: false,
            isDragging: false,
            isResizing: false,
            startX: 0,
            startY: 0,
            startPanX: 0,
            startPanY: 0,
            startHeight: 240
        };

        function getBaseMetrics() {
            const boxW = stage.clientWidth || 320;
            const boxH = stage.clientHeight || state.frameHeight || 240;
            const natW = img.naturalWidth || 0;
            const natH = img.naturalHeight || 0;
            if (natW <= 0 || natH <= 0) {
                return { boxW, boxH, natW: 0, natH: 0, baseScale: 1, dispW: boxW, dispH: boxH };
            }
            const baseScale = state.fitMode === 'cover'
                ? Math.max(boxW / natW, boxH / natH)
                : Math.min(boxW / natW, boxH / natH);
            const dispW = natW * baseScale * state.zoom;
            const dispH = natH * baseScale * state.zoom;
            return { boxW, boxH, natW, natH, baseScale, dispW, dispH };
        }

        function clampPan() {
            const m = getBaseMetrics();
            if (m.natW <= 0) return;
            const maxOffsetX = Math.max(40, (m.dispW - m.boxW) / 2 + 40);
            const maxOffsetY = Math.max(40, (m.dispH - m.boxH) / 2 + 40);
            state.panX = clamp(state.panX, -maxOffsetX, maxOffsetX);
            state.panY = clamp(state.panY, -maxOffsetY, maxOffsetY);
        }

        function updateBadges() {
            const pct = Math.round(state.zoom * 100);
            const fitLabel = state.fitMode === 'cover' ? 'Lấp đầy' : 'Chứa vừa';
            if (sizeBadge) {
                sizeBadge.textContent = `${Math.round(state.frameHeight)}px • ${pct}% • ${fitLabel}`;
            }
            if (zoomBadge) {
                zoomBadge.textContent = `${pct}%`;
            }
            if (fitBtn) {
                fitBtn.title = state.fitMode === 'cover'
                    ? 'Đang ở chế độ Lấp đầy — Bấm để đổi sang Chứa vừa'
                    : 'Đang ở chế độ Chứa vừa — Bấm để đổi sang Lấp đầy';
                const icon = fitBtn.querySelector('i');
                if (icon) {
                    icon.className = state.fitMode === 'cover' ? 'bi bi-aspect-ratio' : 'bi bi-arrows-fullscreen';
                }
            }
        }

        function render() {
            stage.style.height = `${Math.round(state.frameHeight)}px`;
            const m = getBaseMetrics();
            if (m.natW > 0) {
                img.style.width = `${m.dispW}px`;
                img.style.height = `${m.dispH}px`;
                img.style.maxWidth = 'none';
                img.style.maxHeight = 'none';
                img.style.position = 'absolute';
                img.style.left = '50%';
                img.style.top = '50%';
                img.style.objectFit = 'fill';
                img.style.transform = `translate(calc(-50% + ${state.panX}px), calc(-50% + ${state.panY}px))`;
            } else {
                img.style.width = '100%';
                img.style.height = '100%';
                img.style.position = 'static';
                img.style.objectFit = state.fitMode;
                img.style.transform = '';
            }
            updateBadges();
        }

        function resetView(markEdited) {
            state.panX = 0;
            state.panY = 0;
            state.zoom = 1;
            if (markEdited) state.hasEdited = true;
            render();
        }

        function adjustZoom(delta) {
            state.zoom = clamp(Number((state.zoom + delta).toFixed(2)), 0.4, 3.5);
            state.hasEdited = true;
            clampPan();
            render();
        }

        function toggleFitMode() {
            state.fitMode = state.fitMode === 'cover' ? 'contain' : 'cover';
            state.panX = 0;
            state.panY = 0;
            state.zoom = 1;
            state.hasEdited = true;
            render();
        }

        function clearToDefault() {
            if (removeInput) removeInput.value = 'true';
            if (fileInput) fileInput.value = '';
            if (urlInput) urlInput.value = '';
            if (croppedInput) croppedInput.value = '';
            state.hasEdited = false;
            state.panX = 0;
            state.panY = 0;
            state.zoom = 1;
            img.removeAttribute('crossorigin');
            img.src = defaultImg;
        }

        // Ngăn trình duyệt kéo file ảnh mặc định
        img.setAttribute('draggable', 'false');
        img.addEventListener('dragstart', function (e) { e.preventDefault(); });

        // Kéo chuột / chạm trực tiếp để di chuyển vị trí ảnh trong khung
        stage.addEventListener('pointerdown', function (e) {
            if (e.target.closest('button') || e.target.closest('.cake-frame-resize-handle')) return;
            if (e.button !== 0 && e.pointerType === 'mouse') return;
            state.isDragging = true;
            state.startX = e.clientX;
            state.startY = e.clientY;
            state.startPanX = state.panX;
            state.startPanY = state.panY;
            stage.classList.add('is-dragging');
            try { stage.setPointerCapture(e.pointerId); } catch (_) { }
        });

        stage.addEventListener('pointermove', function (e) {
            if (!state.isDragging) return;
            const dx = e.clientX - state.startX;
            const dy = e.clientY - state.startY;
            if (Math.abs(dx) > 1 || Math.abs(dy) > 1) {
                state.hasEdited = true;
            }
            state.panX = state.startPanX + dx;
            state.panY = state.startPanY + dy;
            clampPan();
            render();
        });

        function stopDrag(e) {
            if (!state.isDragging) return;
            state.isDragging = false;
            stage.classList.remove('is-dragging');
            try { stage.releasePointerCapture(e.pointerId); } catch (_) { }
        }
        stage.addEventListener('pointerup', stopDrag);
        stage.addEventListener('pointercancel', stopDrag);

        // Cuộn con lăn chuột ngay trên khung ảnh để phóng to / thu nhỏ
        stage.addEventListener('wheel', function (e) {
            e.preventDefault();
            const factor = e.deltaY < 0 ? 0.08 : -0.08;
            adjustZoom(factor);
        }, { passive: false });

        // Nhấp đúp vào khung ảnh để tự căn giữa vừa khung
        stage.addEventListener('dblclick', function (e) {
            if (e.target.closest('button')) return;
            resetView(true);
        });

        // Kéo mép dưới khung để thay đổi chiều cao khung trực tiếp bằng chuột
        if (resizeHandle) {
            resizeHandle.addEventListener('pointerdown', function (e) {
                e.preventDefault();
                e.stopPropagation();
                state.isResizing = true;
                state.startY = e.clientY;
                state.startHeight = stage.clientHeight || state.frameHeight;
                stage.classList.add('is-resizing');
                try { resizeHandle.setPointerCapture(e.pointerId); } catch (_) { }
            });

            resizeHandle.addEventListener('pointermove', function (e) {
                if (!state.isResizing) return;
                const dy = e.clientY - state.startY;
                state.frameHeight = clamp(state.startHeight + dy, 160, 420);
                state.hasEdited = true;
                clampPan();
                render();
            });

            function stopResize(e) {
                if (!state.isResizing) return;
                state.isResizing = false;
                stage.classList.remove('is-resizing');
                try { resizeHandle.releasePointerCapture(e.pointerId); } catch (_) { }
            }
            resizeHandle.addEventListener('pointerup', stopResize);
            resizeHandle.addEventListener('pointercancel', stopResize);
        }

        // Xử lý chọn file từ máy tính
        if (fileInput) {
            fileInput.addEventListener('change', function (e) {
                const file = e.target.files && e.target.files[0];
                if (!file) return;
                if (removeInput) removeInput.value = 'false';
                const reader = new FileReader();
                reader.onload = function (evt) {
                    img.removeAttribute('crossorigin');
                    img.src = evt.target.result;
                    state.panX = 0;
                    state.panY = 0;
                    state.zoom = 1;
                    state.hasEdited = true;
                };
                reader.readAsDataURL(file);
            });
        }

        // Xử lý nhập đường dẫn URL ảnh
        if (urlInput) {
            urlInput.addEventListener('input', function (e) {
                const val = e.target.value.trim();
                if (val) {
                    if (removeInput) removeInput.value = 'false';
                    img.src = val;
                    state.panX = 0;
                    state.panY = 0;
                    state.zoom = 1;
                    state.hasEdited = false;
                } else if (!fileInput || !fileInput.files.length) {
                    img.src = defaultImg;
                    state.hasEdited = false;
                }
            });
        }

        img.addEventListener('load', function () {
            render();
        });
        window.addEventListener('resize', render);

        function exportCroppedDataUrl() {
            if (removeInput && removeInput.value === 'true') {
                return '';
            }
            const currentSrc = img.getAttribute('src') || '';
            const isDefaultPlaceholder = !currentSrc || currentSrc.indexOf('medicine-default.') !== -1;
            if (!state.hasEdited || isDefaultPlaceholder || !img.complete || img.naturalWidth <= 0) {
                return '';
            }

            try {
                const m = getBaseMetrics();
                if (m.natW <= 0 || m.boxW <= 0 || m.boxH <= 0) {
                    return '';
                }
                const exportScale = Math.min(3, Math.max(2, 840 / m.boxW));
                const canvas = document.createElement('canvas');
                canvas.width = Math.round(m.boxW * exportScale);
                canvas.height = Math.round(m.boxH * exportScale);

                const ctx = canvas.getContext('2d');
                if (!ctx) return '';
                ctx.fillStyle = '#FFF9FA';
                ctx.fillRect(0, 0, canvas.width, canvas.height);

                const drawW = m.dispW * exportScale;
                const drawH = m.dispH * exportScale;
                const drawX = (canvas.width - drawW) / 2 + (state.panX * exportScale);
                const drawY = (canvas.height - drawH) / 2 + (state.panY * exportScale);

                ctx.imageSmoothingEnabled = true;
                ctx.imageSmoothingQuality = 'high';
                ctx.drawImage(img, drawX, drawY, drawW, drawH);

                return canvas.toDataURL('image/jpeg', 0.92);
            } catch (_) {
                // Fallback an toàn nếu ảnh ngoài bị chặn CORS canvas
                return '';
            }
        }

        function markSaved(newUrl) {
            if (removeInput) removeInput.value = 'false';
            if (fileInput) fileInput.value = '';
            if (croppedInput) croppedInput.value = '';
            if (urlInput && typeof newUrl === 'string') {
                urlInput.value = newUrl;
            }
            state.hasEdited = false;
            state.panX = 0;
            state.panY = 0;
            state.zoom = 1;
            if (newUrl) {
                const sep = newUrl.includes('?') ? '&' : '?';
                img.removeAttribute('crossorigin');
                img.src = newUrl + sep + 'v=' + Date.now();
            } else {
                render();
            }
        }

        // Xuất ảnh đã căn khung chuẩn pixel khi lưu form (nếu Admin đã căn chỉnh)
        if (form && croppedInput) {
            form.addEventListener('submit', function () {
                croppedInput.value = exportCroppedDataUrl();
            });
        }

        // Khởi chạy render ban đầu
        if (img.complete) render();

        return {
            adjustZoom,
            toggleFitMode,
            resetView: function () { resetView(true); },
            clearToDefault,
            exportCroppedDataUrl,
            markSaved,
            hasPendingChanges: function () {
                return Boolean(
                    state.hasEdited ||
                    (removeInput && removeInput.value === 'true') ||
                    (fileInput && fileInput.files && fileInput.files.length > 0)
                );
            }
        };
    }

    global.CakeImageFramer = { init };
})(window);
