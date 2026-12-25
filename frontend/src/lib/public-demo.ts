/**
 * The public demo is this same build reached through a Cloudflare quick tunnel (scripts/demo/public-demo.sh), so it
 * is recognised by the address in the browser: no separate build, and localhost never shows the notice.
 */
const TUNNEL_HOST_SUFFIX = ".trycloudflare.com";

export const PUBLIC_DEMO_NOTICE = "Bản demo đồ án — dữ liệu minh họa, thanh toán thử nghiệm";

export function isPublicDemoHost(hostname: string): boolean {
  return hostname.toLowerCase().endsWith(TUNNEL_HOST_SUFFIX);
}
