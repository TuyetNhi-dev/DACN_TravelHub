"use client";

import { createContext, useMemo, type ReactNode } from "react";
import { useAuth } from "@/components/auth/AuthProvider";
import { useResource } from "@/hooks/useResource";
import { isOperator } from "@/lib/auth";
import { getNewServiceRequestCount } from "@/services/admin-service-requests";
import { getMyUnreadRequestCount } from "@/services/my-service-requests";

export interface NewRequestCount {
  /** Service requests nobody has contacted yet; 0 while loading, on error or for customers. */
  count: number;
  /** Loads the count again, e.g. after staff changed a request's status. */
  refresh: () => void;
  /** The signed-in person's own requests with a staff reply not opened yet ("Yêu cầu của tôi"). */
  myUnread: number;
  /** Loads it again after a request was opened. */
  refreshMine: () => void;
}

export const NewRequestCountContext = createContext<NewRequestCount | null>(null);

/**
 * One count for the header badge and the admin menu badge, so a page asks the API once instead of once per badge.
 * Only staff and admins who accepted the terms load the queue count (customers would get 403); everyone signed in
 * loads their own unread replies.
 */
export function NewRequestCountProvider({ children }: { children: ReactNode }) {
  const { session } = useAuth();
  const enabled = Boolean(session?.termsAccepted) && isOperator(session?.user);
  // Keyed by user, so signing in as another operator loads that account's view.
  const key = enabled && session ? `admin:new-requests:${session.user.id}` : null;
  const { state, retry } = useResource(key, getNewServiceRequestCount);
  const count = state.status === "ready" ? state.data : 0;
  const mineKey = session?.termsAccepted ? `my-requests:unread:${session.user.id}` : null;
  const mine = useResource(mineKey, getMyUnreadRequestCount);
  const myUnread = mine.state.status === "ready" ? mine.state.data : 0;
  const value = useMemo(() => ({ count, refresh: retry, myUnread, refreshMine: mine.retry }),
    [count, retry, myUnread, mine.retry]);
  return <NewRequestCountContext.Provider value={value}>{children}</NewRequestCountContext.Provider>;
}
