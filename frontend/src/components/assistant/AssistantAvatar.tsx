/**
 * Hành's mark, drawn for SàiHành (no outside artwork): a sun rising behind a hill with a winding road, in the brand
 * colours from tokens.css, so it follows the light and dark themes. Decorative: the name is always written next to it.
 */
export function AssistantAvatar({ size = 32 }: { size?: number }) {
  return (
    <svg className="assistant-mark" width={size} height={size} viewBox="0 0 32 32" aria-hidden="true"
      focusable="false">
      <circle className="assistant-mark-bg" cx="16" cy="16" r="16" />
      <circle className="assistant-mark-sun" cx="20.5" cy="11.5" r="4.5" />
      <path className="assistant-mark-hill" d="M0 20.5c5-4.5 10-5 15-2.5s11 2.5 17-.5V32H0Z" />
      <path className="assistant-mark-road" d="M13 32c0-4 6-4.5 6-8s-3.5-3.5-3.5-5.5" />
    </svg>
  );
}
