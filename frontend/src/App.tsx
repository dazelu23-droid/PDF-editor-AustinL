import { useRef, useState } from "react";
import "./App.css";
import { downloadUrl, stampSignature, uploadDocument } from "./api";
import { FormPanel } from "./components/FormPanel";
import { MenuBar } from "./components/MenuBar";
import { Sidebar } from "./components/Sidebar";
import { SignaturePad } from "./components/SignaturePad";
import { TitleBar } from "./components/TitleBar";
import { Toolbar } from "./components/Toolbar";
import { Viewer } from "./components/Viewer";
import type { DocumentSummary, Tool } from "./types";

function App() {
  const [doc, setDoc] = useState<DocumentSummary | null>(null);
  const [page, setPage] = useState(1);
  const [zoom, setZoom] = useState(1);
  const [rotation, setRotation] = useState(0);
  const [tool, setTool] = useState<Tool>("select");
  const [version, setVersion] = useState(0);
  const [showFormPanel, setShowFormPanel] = useState(false);
  const [signaturePlacement, setSignaturePlacement] = useState<{ x: number; y: number } | null>(null);
  const [error, setError] = useState<string | null>(null);
  const fileInputRef = useRef<HTMLInputElement>(null);

  function bumpVersion() {
    setVersion((v) => v + 1);
  }

  async function handleFile(file: File) {
    setError(null);
    try {
      const summary = await uploadDocument(file);
      setDoc(summary);
      setPage(1);
      setZoom(1);
      setRotation(0);
      setTool("select");
      bumpVersion();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Upload failed");
    }
  }

  function clampPage(p: number) {
    if (!doc) return 1;
    return Math.max(1, Math.min(doc.pageCount, p));
  }

  async function confirmSignature(pngDataUrl: string) {
    if (!doc || !signaturePlacement) return;
    await stampSignature(doc.id, {
      page,
      x: signaturePlacement.x,
      y: signaturePlacement.y - 0.03,
      width: 0.18,
      height: 0.06,
      imageBase64: pngDataUrl,
    });
    setSignaturePlacement(null);
    setTool("select");
    bumpVersion();
  }

  return (
    <div className="app-shell">
      <input
        ref={fileInputRef}
        type="file"
        accept="application/pdf"
        style={{ display: "none" }}
        onChange={(e) => {
          const file = e.target.files?.[0];
          if (file) handleFile(file);
          e.target.value = "";
        }}
      />

      <TitleBar docTitle={doc?.fileName ?? "No document"} />

      <MenuBar
        activeTool={tool}
        disabled={!doc}
        onOpen={() => fileInputRef.current?.click()}
        onDownload={() => {
          if (doc) window.open(downloadUrl(doc.id), "_blank");
        }}
        onSelectTool={setTool}
        onFillForm={() => setShowFormPanel(true)}
        onZoomIn={() => setZoom((z) => Math.min(3, +(z + 0.15).toFixed(2)))}
        onZoomOut={() => setZoom((z) => Math.max(0.4, +(z - 0.15).toFixed(2)))}
        onFit={() => setZoom(1)}
        onRotate={() => setRotation((r) => (r + 90) % 360)}
      />

      <Toolbar
        page={page}
        totalPages={doc?.pageCount ?? 0}
        zoom={zoom}
        hasDocument={!!doc}
        onPageChange={(p) => setPage(clampPage(p))}
        onZoomIn={() => setZoom((z) => Math.min(3, +(z + 0.15).toFixed(2)))}
        onZoomOut={() => setZoom((z) => Math.max(0.4, +(z - 0.15).toFixed(2)))}
        onFit={() => setZoom(1)}
        onRotate={() => setRotation((r) => (r + 90) % 360)}
        onUploadClick={() => fileInputRef.current?.click()}
        onDownload={() => {
          if (doc) window.open(downloadUrl(doc.id), "_blank");
        }}
      />

      <div className="app-body">
        {doc && (
          <Sidebar
            docId={doc.id}
            pageCount={doc.pageCount}
            currentPage={page}
            onSelect={(p) => setPage(p)}
            version={version}
          />
        )}

        <div className="viewer-area">
          {!doc && (
            <div className="empty-state">
              <p>Open a PDF to get started.</p>
              <button className="btn btn-primary" onClick={() => fileInputRef.current?.click()}>
                Open PDF…
              </button>
              {error && <p className="error-text">{error}</p>}
            </div>
          )}
          {doc && (
            <Viewer
              docId={doc.id}
              page={page}
              zoom={zoom}
              rotation={rotation}
              activeTool={tool}
              version={version}
              onChanged={bumpVersion}
              onPlaceSignature={(x, y) => setSignaturePlacement({ x, y })}
            />
          )}
        </div>
      </div>

      <div className="status-bar">
        <span>{doc ? `Page ${page} of ${doc.pageCount}` : "No document"}</span>
        <span>{Math.round(zoom * 100)}%</span>
        <span>{tool === "select" ? "Ready" : `Active: ${tool}`}</span>
        <div className="status-spacer" />
        <span>{doc?.fileName ?? ""}</span>
      </div>

      {signaturePlacement && (
        <SignaturePad onConfirm={confirmSignature} onCancel={() => setSignaturePlacement(null)} />
      )}

      {showFormPanel && doc && (
        <FormPanel docId={doc.id} onClose={() => setShowFormPanel(false)} onFilled={bumpVersion} />
      )}
    </div>
  );
}

export default App;
