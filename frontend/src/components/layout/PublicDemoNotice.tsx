"use client";

import { useSyncExternalStore } from "react";
import { isPublicDemoHost, PUBLIC_DEMO_NOTICE } from "@/lib/public-demo";

// The address bar does not change while the page is open, so there is nothing to subscribe to.
const subscribeNever = () => () => {};

/** Footer line shown only on the public tunnel address; the server render (and localhost) shows nothing. */
export function PublicDemoNotice() {
  const onPublicDemo = useSyncExternalStore(subscribeNever, () => isPublicDemoHost(window.location.hostname),
    () => false);
  if (!onPublicDemo) return null;
  return <p className="site-footer-public-demo" role="note">{PUBLIC_DEMO_NOTICE}</p>;
}
