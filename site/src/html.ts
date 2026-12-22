/** Tagged template that escapes everything put into it, except other Html values. */
export class Html { constructor(readonly text: string) {} }
type Value = Html | string | number | null | undefined | false | Value[];
const ESC: Record<string, string> = { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" };
function show(v: Value): string {
  if (v === null || v === undefined || v === false) return "";
  if (Array.isArray(v)) return v.map(show).join("");
  return v instanceof Html ? v.text : String(v).replace(/[&<>"']/g, (c) => ESC[c]);
}
export const html = (s: TemplateStringsArray, ...v: Value[]): Html => new Html(s.reduce((a, t, i) => a + show(v[i - 1]) + t));
