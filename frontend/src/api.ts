import type {
  AddAnnotationRequest,
  AnnotationDto,
  DocumentSummary,
  FormFieldDto,
  SignatureRequest,
  TextBlockDto,
} from "./types";

const BASE = "http://localhost:5080/api/documents";

async function unwrap<T>(res: Response): Promise<T> {
  if (!res.ok) {
    throw new Error(`Request failed: ${res.status} ${res.statusText}`);
  }
  if (res.status === 204) return undefined as T;
  return (await res.json()) as T;
}

export async function uploadDocument(file: File): Promise<DocumentSummary> {
  const form = new FormData();
  form.append("file", file);
  const res = await fetch(`${BASE}/`, { method: "POST", body: form });
  return unwrap<DocumentSummary>(res);
}

export function pageImageUrl(id: string, page: number, dpi = 144, cacheBust = 0): string {
  return `${BASE}/${id}/pages/${page}?dpi=${dpi}&_=${cacheBust}`;
}

export async function listAnnotations(id: string, page?: number): Promise<AnnotationDto[]> {
  const qs = page ? `?page=${page}` : "";
  const res = await fetch(`${BASE}/${id}/annotations${qs}`);
  return unwrap<AnnotationDto[]>(res);
}

export async function addAnnotation(id: string, req: AddAnnotationRequest): Promise<AnnotationDto> {
  const res = await fetch(`${BASE}/${id}/annotations`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(req),
  });
  return unwrap<AnnotationDto>(res);
}

export async function deleteAnnotation(id: string, annotationId: string): Promise<void> {
  const res = await fetch(`${BASE}/${id}/annotations/${annotationId}`, { method: "DELETE" });
  await unwrap<void>(res);
}

export async function stampSignature(id: string, req: SignatureRequest): Promise<void> {
  const res = await fetch(`${BASE}/${id}/signature`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(req),
  });
  await unwrap<void>(res);
}

export async function getFormFields(id: string): Promise<FormFieldDto[]> {
  const res = await fetch(`${BASE}/${id}/form-fields`);
  return unwrap<FormFieldDto[]>(res);
}

export async function fillFormFields(id: string, values: Record<string, string>): Promise<void> {
  const res = await fetch(`${BASE}/${id}/form-fields`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ values }),
  });
  await unwrap<void>(res);
}

export function downloadUrl(id: string): string {
  return `${BASE}/${id}/download`;
}

export async function getTextBlocks(id: string, page: number): Promise<TextBlockDto[]> {
  const res = await fetch(`${BASE}/${id}/pages/${page}/text`);
  return unwrap<TextBlockDto[]>(res);
}

interface NormRect {
  x: number;
  y: number;
  width: number;
  height: number;
}

// White-out the given blocks and restamp `newText` (wrapped) into `target`.
// For a single-line edit, erase and target are the same block. For a region
// edit, erase is every selected block and target is their bounding box.
export async function editTextRegion(
  id: string,
  page: number,
  erase: NormRect[],
  target: NormRect,
  newText: string
): Promise<void> {
  const res = await fetch(`${BASE}/${id}/edit-text`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({
      page,
      erase: erase.map((e) => ({ x: e.x, y: e.y, width: e.width, height: e.height })),
      target: { x: target.x, y: target.y, width: target.width, height: target.height },
      newText,
    }),
  });
  await unwrap<void>(res);
}
