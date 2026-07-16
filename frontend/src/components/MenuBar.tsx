import { useState } from "react";
import type { Tool } from "../types";

interface Props {
  activeTool: Tool;
  disabled: boolean; // no document loaded
  onOpen: () => void;
  onDownload: () => void;
  onSelectTool: (t: Tool) => void;
  onFillForm: () => void;
  onZoomIn: () => void;
  onZoomOut: () => void;
  onFit: () => void;
  onRotate: () => void;
}

interface Item {
  label?: string;
  shortcut?: string;
  checked?: boolean;
  onClick?: () => void;
  disabled?: boolean;
  divider?: boolean;
}

export function MenuBar({
  activeTool,
  disabled,
  onOpen,
  onDownload,
  onSelectTool,
  onFillForm,
  onZoomIn,
  onZoomOut,
  onFit,
  onRotate,
}: Props) {
  const [open, setOpen] = useState<string | null>(null);

  const menus: { name: string; label: string; items: Item[] }[] = [
    {
      name: "file",
      label: "File",
      items: [
        { label: "Open…", shortcut: "⌘O", onClick: onOpen },
        { divider: true },
        { label: "Download PDF…", shortcut: "⌘S", onClick: onDownload, disabled },
      ],
    },
    {
      name: "edit",
      label: "Edit",
      items: [
        { label: "Edit Existing Text", checked: activeTool === "text", onClick: () => onSelectTool("text"), disabled },
        { divider: true },
        { label: "Select / Pan", checked: activeTool === "select", onClick: () => onSelectTool("select"), disabled },
        { label: "Find…", shortcut: "⌘F", disabled: true },
      ],
    },
    {
      name: "view",
      label: "View",
      items: [
        { label: "Zoom In", shortcut: "⌘+", onClick: onZoomIn, disabled },
        { label: "Zoom Out", shortcut: "⌘−", onClick: onZoomOut, disabled },
        { label: "Fit Page", onClick: onFit, disabled },
        { divider: true },
        { label: "Rotate Page", onClick: onRotate, disabled },
      ],
    },
    {
      name: "tools",
      label: "Tools",
      items: [
        { label: "Highlight", checked: activeTool === "highlight", onClick: () => onSelectTool("highlight"), disabled },
        { label: "Text Note", checked: activeTool === "freetext", onClick: () => onSelectTool("freetext"), disabled },
        { label: "Draw", checked: activeTool === "ink", onClick: () => onSelectTool("ink"), disabled },
        { label: "Comment", checked: activeTool === "comment", onClick: () => onSelectTool("comment"), disabled },
        { divider: true },
        { label: "Signature", checked: activeTool === "signature", onClick: () => onSelectTool("signature"), disabled },
        { label: "Fill & Sign Form", onClick: onFillForm, disabled },
      ],
    },
  ];

  function runItem(item: Item) {
    setOpen(null);
    if (!item.disabled) item.onClick?.();
  }

  return (
    <div className="menu-bar">
      {menus.map((m) => (
        <div className="menu-slot" key={m.name}>
          <button
            className={`menu-btn ${open === m.name ? "open" : ""}`}
            onMouseDown={(e) => {
              e.preventDefault();
              setOpen((cur) => (cur === m.name ? null : m.name));
            }}
            onMouseEnter={() => {
              if (open !== null) setOpen(m.name);
            }}
          >
            {m.label}
          </button>

          {open === m.name && (
            <div className="menu-dropdown">
              {m.items.map((item, i) =>
                item.divider ? (
                  <div className="menu-divider" key={i} />
                ) : (
                  <button
                    className={`menu-item ${item.disabled ? "disabled" : ""}`}
                    key={i}
                    onClick={() => runItem(item)}
                  >
                    <span className="menu-item-check">{item.checked ? "✓" : ""}</span>
                    <span className="menu-item-label">{item.label}</span>
                    <span className="menu-item-shortcut">{item.shortcut}</span>
                  </button>
                )
              )}
            </div>
          )}
        </div>
      ))}

      <div className="menu-spacer" />

      {open !== null && <div className="menu-catcher" onMouseDown={() => setOpen(null)} />}
    </div>
  );
}
