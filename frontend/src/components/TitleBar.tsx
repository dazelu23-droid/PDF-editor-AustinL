interface Props {
  docTitle: string;
}

export function TitleBar({ docTitle }: Props) {
  return (
    <div className="title-bar">
      <div className="title-bar-dots">
        <span />
        <span />
        <span className="accent" />
      </div>
      <div className="title-bar-label">{docTitle} — Paperfold Editor</div>
      <div className="title-bar-spacer" />
    </div>
  );
}
