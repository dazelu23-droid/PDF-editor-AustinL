import { useState } from "react";

interface Props {
  lineCount: number;
  initialText: string;
  onConfirm: (text: string) => void;
  onCancel: () => void;
}

export function TextEditDialog({ lineCount, initialText, onConfirm, onCancel }: Props) {
  const [text, setText] = useState(initialText);
  const [saving, setSaving] = useState(false);

  async function save() {
    setSaving(true);
    try {
      await onConfirm(text);
    } finally {
      setSaving(false);
    }
  }

  return (
    <div className="dialog-backdrop">
      <div className="dialog">
        <div className="dialog-title">
          {lineCount > 1 ? `Edit ${lineCount} lines` : "Edit text"}
        </div>
        <textarea
          className="input textedit-area"
          value={text}
          autoFocus
          onChange={(e) => setText(e.target.value)}
          onKeyDown={(e) => {
            if (e.key === "Enter" && (e.metaKey || e.ctrlKey)) save();
          }}
        />
        <div className="dialog-body">Original text is covered and replaced. ⌘/Ctrl+Enter to save.</div>
        <div className="dialog-actions">
          <button className="btn" onClick={onCancel}>
            Cancel
          </button>
          <button className="btn btn-primary" disabled={saving} onClick={save}>
            {saving ? "Saving…" : "Save"}
          </button>
        </div>
      </div>
    </div>
  );
}
