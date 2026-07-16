import { useEffect, useState } from "react";
import { fillFormFields, getFormFields } from "../api";
import type { FormFieldDto } from "../types";

interface Props {
  docId: string;
  onClose: () => void;
  onFilled: () => void;
}

export function FormPanel({ docId, onClose, onFilled }: Props) {
  const [fields, setFields] = useState<FormFieldDto[] | null>(null);
  const [values, setValues] = useState<Record<string, string>>({});
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    getFormFields(docId).then((f) => {
      setFields(f);
      const initial: Record<string, string> = {};
      for (const field of f) initial[field.name] = field.value ?? "";
      setValues(initial);
    });
  }, [docId]);

  async function save() {
    setSaving(true);
    try {
      await fillFormFields(docId, values);
      onFilled();
      onClose();
    } finally {
      setSaving(false);
    }
  }

  return (
    <div className="dialog-backdrop">
      <div className="dialog">
        <div className="dialog-title">Fill &amp; sign form</div>
        {fields === null && <div className="dialog-body">Loading form fields…</div>}
        {fields !== null && fields.length === 0 && (
          <div className="dialog-body">This PDF has no fillable form fields.</div>
        )}
        {fields !== null && fields.length > 0 && (
          <div className="form-fields">
            {fields.map((f) => (
              <div key={f.name} className="field">
                <label>
                  {f.name} <span className="text-muted">({f.type})</span>
                </label>
                <input
                  className="input"
                  value={values[f.name] ?? ""}
                  onChange={(e) => setValues((v) => ({ ...v, [f.name]: e.target.value }))}
                />
              </div>
            ))}
          </div>
        )}
        <div className="dialog-actions">
          <button className="btn" onClick={onClose}>
            Cancel
          </button>
          <button
            className="btn btn-primary"
            disabled={saving || !fields || fields.length === 0}
            onClick={save}
          >
            {saving ? "Saving…" : "Save"}
          </button>
        </div>
      </div>
    </div>
  );
}
