interface Props {
  page: number;
  totalPages: number;
  zoom: number;
  onPageChange: (page: number) => void;
  onZoomIn: () => void;
  onZoomOut: () => void;
  onFit: () => void;
  onRotate: () => void;
  onUploadClick: () => void;
  onDownload: () => void;
  hasDocument: boolean;
}

export function Toolbar({
  page,
  totalPages,
  zoom,
  onPageChange,
  onZoomIn,
  onZoomOut,
  onFit,
  onRotate,
  onUploadClick,
  onDownload,
  hasDocument,
}: Props) {
  return (
    <div className="toolbar">
      <button className="btn" onClick={onUploadClick}>
        Open PDF…
      </button>

      <div className="toolbar-divider" />

      <button className="btn btn-icon" disabled={!hasDocument || page <= 1} onClick={() => onPageChange(page - 1)}>
        ‹
      </button>
      <div className="toolbar-page">
        <input
          className="input"
          style={{ width: 44, textAlign: "center" }}
          value={hasDocument ? page : ""}
          disabled={!hasDocument}
          onChange={(e) => {
            const v = parseInt(e.target.value, 10);
            if (!isNaN(v)) onPageChange(v);
          }}
        />
        <span className="text-muted">of {hasDocument ? totalPages : "–"}</span>
      </div>
      <button className="btn btn-icon" disabled={!hasDocument || page >= totalPages} onClick={() => onPageChange(page + 1)}>
        ›
      </button>

      <div className="toolbar-divider" />

      <button className="btn btn-icon" disabled={!hasDocument} onClick={onZoomOut}>
        −
      </button>
      <div className="toolbar-zoom">{Math.round(zoom * 100)}%</div>
      <button className="btn btn-icon" disabled={!hasDocument} onClick={onZoomIn}>
        +
      </button>
      <button className="btn" disabled={!hasDocument} onClick={onFit}>
        Fit
      </button>

      <div className="toolbar-divider" />

      <button className="btn btn-icon" disabled={!hasDocument} onClick={onRotate} title="Rotate page">
        ↻
      </button>

      <div className="toolbar-spacer" />

      <button className="btn btn-primary" disabled={!hasDocument} onClick={onDownload}>
        Download PDF
      </button>
    </div>
  );
}
