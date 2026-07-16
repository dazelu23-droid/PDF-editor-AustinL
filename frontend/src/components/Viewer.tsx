import { useEffect, useRef, useState } from "react";
import { addAnnotation, editTextRegion, getTextBlocks, pageImageUrl } from "../api";
import type { TextBlockDto, Tool } from "../types";
import { TextEditDialog } from "./TextEditDialog";

interface Props {
  docId: string;
  page: number;
  zoom: number;
  rotation: number;
  activeTool: Tool;
  version: number;
  onChanged: () => void;
  onPlaceSignature: (x: number, y: number) => void;
}

interface Pt {
  x: number;
  y: number;
}

interface DragRect {
  x0: number;
  y0: number;
  x1: number;
  y1: number;
}

const HIGHLIGHT_COLOR = "#F5C542";
const INK_COLOR = "#E05252";
const FREETEXT_COLOR = "#3399FF";

// Drag distance (normalized fraction of page) below which a press counts as a click.
const CLICK_THRESHOLD = 0.01;

function rectsIntersect(a: TextBlockDto, r: DragRect): boolean {
  const ax1 = a.x + a.width;
  const ay1 = a.y + a.height;
  const rx0 = Math.min(r.x0, r.x1);
  const ry0 = Math.min(r.y0, r.y1);
  const rx1 = Math.max(r.x0, r.x1);
  const ry1 = Math.max(r.y0, r.y1);
  return a.x < rx1 && ax1 > rx0 && a.y < ry1 && ay1 > ry0;
}

function blockContains(block: TextBlockDto, p: Pt): boolean {
  return p.x >= block.x && p.x <= block.x + block.width && p.y >= block.y && p.y <= block.y + block.height;
}

function boundsOf(blocks: TextBlockDto[]) {
  const minX = Math.min(...blocks.map((b) => b.x));
  const minY = Math.min(...blocks.map((b) => b.y));
  const maxX = Math.max(...blocks.map((b) => b.x + b.width));
  const maxY = Math.max(...blocks.map((b) => b.y + b.height));
  return { x: minX, y: minY, width: maxX - minX, height: maxY - minY };
}

export function Viewer({ docId, page, zoom, rotation, activeTool, version, onChanged, onPlaceSignature }: Props) {
  const containerRef = useRef<HTMLDivElement>(null);
  const [dragRect, setDragRect] = useState<DragRect | null>(null);
  const inkPoints = useRef<Pt[]>([]);
  const [inkPreview, setInkPreview] = useState<Pt[]>([]);
  const draggingKind = useRef<"highlight" | "ink" | "text" | null>(null);

  const [textBlocks, setTextBlocks] = useState<TextBlockDto[]>([]);
  const textStart = useRef<Pt | null>(null);
  const [selectedIds, setSelectedIds] = useState<Set<string>>(new Set());
  const [editing, setEditing] = useState<{ blocks: TextBlockDto[]; text: string } | null>(null);

  useEffect(() => {
    if (activeTool !== "text") {
      setTextBlocks([]);
      setSelectedIds(new Set());
      return;
    }
    let cancelled = false;
    getTextBlocks(docId, page).then((blocks) => {
      if (!cancelled) {
        setTextBlocks(blocks);
        setSelectedIds(new Set());
      }
    });
    return () => {
      cancelled = true;
    };
  }, [docId, page, activeTool, version]);

  function normPoint(e: React.PointerEvent): Pt {
    const rect = containerRef.current!.getBoundingClientRect();
    const x = (e.clientX - rect.left) / rect.width;
    const y = (e.clientY - rect.top) / rect.height;
    return { x: Math.min(1, Math.max(0, x)), y: Math.min(1, Math.max(0, y)) };
  }

  async function openSingleEdit(block: TextBlockDto) {
    setEditing({ blocks: [block], text: block.text });
  }

  async function openRegionEdit(blocks: TextBlockDto[]) {
    if (blocks.length === 0) return;
    if (blocks.length === 1) {
      setEditing({ blocks, text: blocks[0].text });
    } else {
      // Preserve line order top-to-bottom.
      const sorted = [...blocks].sort((a, b) => a.y - b.y);
      setEditing({ blocks: sorted, text: sorted.map((b) => b.text).join("\n") });
    }
  }

  async function saveEdit(text: string) {
    if (!editing) return;
    const blocks = editing.blocks;
    const target = blocks.length === 1 ? blocks[0] : boundsOf(blocks);
    await editTextRegion(
      docId,
      page,
      blocks.map((b) => ({ x: b.x, y: b.y, width: b.width, height: b.height })),
      { x: target.x, y: target.y, width: target.width, height: target.height },
      text
    );
    setEditing(null);
    onChanged();
  }

  async function handlePointerDown(e: React.PointerEvent<HTMLDivElement>) {
    if (activeTool === "select") return;
    const p = normPoint(e);

    if (activeTool === "text") {
      (e.target as Element).setPointerCapture(e.pointerId);
      draggingKind.current = "text";
      textStart.current = p;
      setDragRect({ x0: p.x, y0: p.y, x1: p.x, y1: p.y });
      return;
    }

    if (activeTool === "highlight" || activeTool === "ink") {
      (e.target as Element).setPointerCapture(e.pointerId);
      draggingKind.current = activeTool;
      if (activeTool === "highlight") {
        setDragRect({ x0: p.x, y0: p.y, x1: p.x, y1: p.y });
      } else {
        inkPoints.current = [p];
        setInkPreview([p]);
      }
      return;
    }

    if (activeTool === "freetext") {
      const text = window.prompt("Text note:");
      if (text) {
        await addAnnotation(docId, { page, type: "freetext", x: p.x, y: p.y, width: 0.28, height: 0.1, text, color: FREETEXT_COLOR });
        onChanged();
      }
      return;
    }

    if (activeTool === "comment") {
      const text = window.prompt("Comment:");
      if (text) {
        await addAnnotation(docId, { page, type: "comment", x: p.x, y: p.y, width: 0.04, height: 0.04, text });
        onChanged();
      }
      return;
    }

    if (activeTool === "signature") {
      onPlaceSignature(p.x, p.y);
      return;
    }
  }

  function handlePointerMove(e: React.PointerEvent<HTMLDivElement>) {
    if (!draggingKind.current) return;
    const p = normPoint(e);
    if (draggingKind.current === "highlight" || draggingKind.current === "text") {
      setDragRect((r) => (r ? { ...r, x1: p.x, y1: p.y } : r));
    } else if (draggingKind.current === "ink") {
      inkPoints.current.push(p);
      setInkPreview([...inkPoints.current]);
    }
  }

  async function handlePointerUp() {
    const kind = draggingKind.current;
    draggingKind.current = null;

    if (kind === "text") {
      const start = textStart.current;
      textStart.current = null;
      const rect = dragRect;
      setDragRect(null);
      if (start && rect) {
        const dx = Math.abs(rect.x1 - rect.x0);
        const dy = Math.abs(rect.y1 - rect.y0);
        if (dx < CLICK_THRESHOLD && dy < CLICK_THRESHOLD) {
          // Click: edit the line under the cursor.
          const hit = textBlocks.find((b) => blockContains(b, start));
          if (hit) await openSingleEdit(hit);
        } else {
          // Drag: select every line intersecting the window.
          const hits = textBlocks.filter((b) => rectsIntersect(b, rect));
          if (hits.length > 0) {
            setSelectedIds(new Set(hits.map((h) => h.id)));
            await openRegionEdit(hits);
          } else {
            setSelectedIds(new Set());
          }
        }
      }
      return;
    }

    if (kind === "highlight" && dragRect) {
      const x = Math.min(dragRect.x0, dragRect.x1);
      const y = Math.min(dragRect.y0, dragRect.y1);
      const width = Math.abs(dragRect.x1 - dragRect.x0);
      const height = Math.abs(dragRect.y1 - dragRect.y0);
      setDragRect(null);
      if (width > 0.01 && height > 0.005) {
        await addAnnotation(docId, { page, type: "highlight", x, y, width, height, color: HIGHLIGHT_COLOR });
        onChanged();
      }
      return;
    }

    if (kind === "ink") {
      const pts = inkPoints.current;
      inkPoints.current = [];
      setInkPreview([]);
      if (pts.length >= 2) {
        const xs = pts.map((p) => p.x);
        const ys = pts.map((p) => p.y);
        const x = Math.min(...xs);
        const y = Math.min(...ys);
        const width = Math.max(...xs) - x || 0.001;
        const height = Math.max(...ys) - y || 0.001;
        const strokes = [pts.flatMap((p) => [p.x, p.y])];
        await addAnnotation(docId, { page, type: "ink", x, y, width, height, strokes, color: INK_COLOR });
        onChanged();
      }
    }
  }

  const cursor = activeTool === "select" ? "default" : "crosshair";

  return (
    <div className="viewer">
      <div
        className="viewer-page"
        ref={containerRef}
        style={{ transform: `scale(${zoom}) rotate(${rotation}deg)`, cursor }}
        onPointerDown={handlePointerDown}
        onPointerMove={handlePointerMove}
        onPointerUp={handlePointerUp}
      >
        <img src={pageImageUrl(docId, page, 144, version)} alt={`Page ${page}`} draggable={false} />

        {/* Text line hit-targets (visual hints; click/drag handled on the container). */}
        {activeTool === "text" &&
          textBlocks.map((b) => (
            <div
              key={b.id}
              className={`text-hit ${selectedIds.has(b.id) ? "selected" : ""}`}
              title={b.text}
              style={{
                left: `${b.x * 100}%`,
                top: `${b.y * 100}%`,
                width: `${b.width * 100}%`,
                height: `${b.height * 100}%`,
              }}
            />
          ))}

        {dragRect && (draggingKind.current === "highlight" || draggingKind.current === "text") && (
          <div
            className={`drag-preview ${draggingKind.current === "text" ? "text-select" : "highlight"}`}
            style={{
              left: `${Math.min(dragRect.x0, dragRect.x1) * 100}%`,
              top: `${Math.min(dragRect.y0, dragRect.y1) * 100}%`,
              width: `${Math.abs(dragRect.x1 - dragRect.x0) * 100}%`,
              height: `${Math.abs(dragRect.y1 - dragRect.y0) * 100}%`,
            }}
          />
        )}

        {inkPreview.length > 1 && (
          <svg className="ink-preview" viewBox="0 0 100 100" preserveAspectRatio="none">
            <polyline
              points={inkPreview.map((p) => `${p.x * 100},${p.y * 100}`).join(" ")}
              fill="none"
              stroke={INK_COLOR}
              strokeWidth={0.4}
              vectorEffect="non-scaling-stroke"
              strokeLinecap="round"
              strokeLinejoin="round"
            />
          </svg>
        )}
      </div>

      {editing && (
        <TextEditDialog
          lineCount={editing.blocks.length}
          initialText={editing.text}
          onConfirm={saveEdit}
          onCancel={() => setEditing(null)}
        />
      )}
    </div>
  );
}
