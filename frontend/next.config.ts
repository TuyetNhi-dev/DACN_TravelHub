import type { NextConfig } from "next";

const DEFAULT_API_URL = "http://localhost:5108";

/**
 * Safe headers only, same values as the API (backend SecurityHeaders.cs). No full CSP: just frame-ancestors, so the
 * map tiles, Google Sign-In, Unsplash photos and the inline theme script are untouched. Camera stays allowed for the
 * site itself (check-in QR scanner).
 */
export const SECURITY_HEADERS = [
  { key: "Content-Security-Policy", value: "frame-ancestors 'none'" },
  { key: "X-Frame-Options", value: "DENY" },
  { key: "X-Content-Type-Options", value: "nosniff" },
  { key: "Referrer-Policy", value: "strict-origin-when-cross-origin" },
  { key: "Permissions-Policy", value: "camera=(self), microphone=(), geolocation=()" },
];
/** Every page except /api: proxied API answers already carry the backend's copy, and doubled values can misparse. */
export const SECURITY_HEADER_SOURCE = "/:path((?!api/).*)";

const nextConfig: NextConfig = {
  // Lets a build run beside a dev server (or a locked .next on Windows) without touching its output.
  distDir: process.env.NEXT_DIST_DIR || ".next",
  experimental: {
    // Avoid persistence-directory failures when reopening the dev server on Windows.
    turbopackFileSystemCacheForDev: false,
  },
  images: {
    // Every photo comes from src/lib/media.ts; only its hosts are allowed through the optimizer.
    remotePatterns: [{ protocol: "https", hostname: "images.unsplash.com", pathname: "/photo-**" }],
  },
  // Customer pages moved to Vietnamese paths (01/12/2026). Old links (emails, bookmarks) keep working through 301s;
  // specific paths come before the general ones. /admin/* and /payment/result (registered with VNPAY) stay as is.
  async redirects() {
    return [
      ["/hotels/:id/booking", "/khach-san/:id/dat-phong"],
      ["/flights/deals", "/ve-may-bay/san-ve-re"],
      ["/flights/booking", "/ve-may-bay/dat-ve"],
      ["/ve-may-bay/booking", "/ve-may-bay/dat-ve"],
      ["/tours/:path*", "/tour/:path*"],
      ["/hotels/:path*", "/khach-san/:path*"],
      ["/flights/:path*", "/ve-may-bay/:path*"],
      ["/bookings/:path*", "/don-hang/:path*"],
      ["/destinations/:path*", "/diem-den/:path*"],
      ["/branches", "/van-phong"],
      ["/account", "/tai-khoan"],
      ["/login", "/dang-nhap"],
      ["/register", "/dang-ky"],
      ["/verify-email", "/xac-thuc-email"],
      ["/privacy", "/chinh-sach-rieng-tu"],
      ["/terms", "/dieu-khoan"],
    ].map(([source, destination]) => ({ source, destination, permanent: true }));
  },
  async headers() {
    return [{ source: SECURITY_HEADER_SOURCE, headers: SECURITY_HEADERS }];
  },
  async rewrites() {
    // Same-origin proxy: session and CSRF cookies stay first-party and SameSite=Strict keeps working.
    const api = (process.env.API_BASE_URL || DEFAULT_API_URL).replace(/\/$/, "");
    return [{ source: "/api/:path*", destination: `${api}/api/:path*` }];
  },
};

export default nextConfig;
