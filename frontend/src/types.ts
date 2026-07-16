export interface DocumentSummary {
  id: string;
  fileName: string;
  pageCount: number;
  createdAt: string;
}

export type AnnotationType = "highlight" | "freetext" | "ink" | "comment";

export interface AddAnnotationRequest {
  page: number;
  type: AnnotationType;
  x: number;
  y: number;
  width: number;
  height: number;
  text?: string | null;
  color?: string | null;
  strokes?: number[][] | null;
}

export interface AnnotationDto {
  id: string;
  page: number;
  type: AnnotationType;
  x: number;
  y: number;
  width: number;
  height: number;
  text?: string | null;
  color?: string | null;
}

export interface SignatureRequest {
  page: number;
  x: number;
  y: number;
  width: number;
  height: number;
  imageBase64: string;
}

export interface FormFieldDto {
  name: string;
  type: string;
  value?: string | null;
  options?: string[] | null;
}

export type Tool = "select" | "highlight" | "freetext" | "ink" | "comment" | "signature" | "text";

export interface TextBlockDto {
  id: string;
  page: number;
  x: number;
  y: number;
  width: number;
  height: number;
  text: string;
}
