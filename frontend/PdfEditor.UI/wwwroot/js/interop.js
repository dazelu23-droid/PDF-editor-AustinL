// Minimal JS interop for the pieces Blazor has no managed API for:
// element geometry, native pointer capture, and 2D canvas drawing.
window.pdfEditorInterop = {
  clickById(id) {
    document.getElementById(id)?.click();
  },

  resetInputValue(id) {
    const el = document.getElementById(id);
    if (el) el.value = "";
  },

  getBoundingRect(el) {
    const r = el.getBoundingClientRect();
    return { left: r.left, top: r.top, width: r.width, height: r.height };
  },

  setPointerCapture(el, pointerId) {
    try {
      el.setPointerCapture(pointerId);
    } catch {
      // Ignore: capture is a best-effort UX affordance, not load-bearing.
    }
  },

  initSignaturePad(canvas, dotNetRef) {
    const ctx = canvas.getContext("2d");
    let drawing = false;

    function pos(e) {
      const r = canvas.getBoundingClientRect();
      return { x: e.clientX - r.left, y: e.clientY - r.top };
    }

    function down(e) {
      drawing = true;
      const { x, y } = pos(e);
      ctx.beginPath();
      ctx.moveTo(x, y);
    }

    function move(e) {
      if (!drawing) return;
      const { x, y } = pos(e);
      ctx.strokeStyle = "#161826";
      ctx.lineWidth = 2.5;
      ctx.lineCap = "round";
      ctx.lineJoin = "round";
      ctx.lineTo(x, y);
      ctx.stroke();
      dotNetRef.invokeMethodAsync("OnStroke");
    }

    function up() {
      drawing = false;
    }

    canvas.addEventListener("pointerdown", down);
    canvas.addEventListener("pointermove", move);
    canvas.addEventListener("pointerup", up);
    canvas.addEventListener("pointerleave", up);
    canvas._pdfEditorHandlers = { down, move, up };
  },

  disposeSignaturePad(canvas) {
    const h = canvas?._pdfEditorHandlers;
    if (!h) return;
    canvas.removeEventListener("pointerdown", h.down);
    canvas.removeEventListener("pointermove", h.move);
    canvas.removeEventListener("pointerup", h.up);
    canvas.removeEventListener("pointerleave", h.up);
  },

  clearSignaturePad(canvas) {
    const ctx = canvas.getContext("2d");
    ctx.clearRect(0, 0, canvas.width, canvas.height);
  },

  getSignatureDataUrl(canvas) {
    return canvas.toDataURL("image/png");
  },
};
