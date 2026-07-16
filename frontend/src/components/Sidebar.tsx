import { pageImageUrl } from "../api";

interface Props {
  docId: string;
  pageCount: number;
  currentPage: number;
  onSelect: (page: number) => void;
  version: number;
}

export function Sidebar({ docId, pageCount, currentPage, onSelect, version }: Props) {
  const pages = Array.from({ length: pageCount }, (_, i) => i + 1);
  return (
    <div className="sidebar">
      <div className="sidebar-heading">Pages</div>
      <div className="sidebar-list">
        {pages.map((p) => (
          <button key={p} className={`thumb ${p === currentPage ? "active" : ""}`} onClick={() => onSelect(p)}>
            <img src={pageImageUrl(docId, p, 60, version)} alt={`Page ${p}`} draggable={false} />
            <div className="thumb-num">{p}</div>
          </button>
        ))}
      </div>
    </div>
  );
}
