/**
 * Leaves the site with a POST of hidden fields: SePay's checkout opens from a signed HTML form, not a link, so the
 * browser itself must submit the fields exactly as the server signed them.
 */
export function postForm(url: string, fields: Record<string, string>): void {
  const form = document.createElement("form");
  form.method = "POST";
  form.action = url;
  for (const [name, value] of Object.entries(fields)) {
    const input = document.createElement("input");
    input.type = "hidden";
    input.name = name;
    input.value = value;
    form.append(input);
  }
  document.body.append(form);
  form.submit();
}
