/** Mirrors TravelHub.Api.Features.ServiceRequests (service_requests.service_type, migration 012). */
export type ServiceRequestType = "attraction_tickets" | "car_rental" | "visa" | "group_tour";

export const SERVICE_REQUEST_TYPES: readonly ServiceRequestType[] =
  ["attraction_tickets", "car_rental", "visa", "group_tour"];

export type ServiceRequestStatus = "new" | "contacted" | "closed";

export const SERVICE_REQUEST_STATUSES: readonly ServiceRequestStatus[] = ["new", "contacted", "closed"];

/** Back office: one row of GET /api/admin/service-requests. */
export interface ServiceRequestSummary {
  id: string;
  code: string;
  serviceType: string;
  fullName: string;
  phone: string;
  email: string | null;
  status: string;
  assignedUserId: string | null;
  assignedToName: string | null;
  createdAt: string;
  updatedAt: string;
  /** Customer messages no staff member has opened yet ("Khách trả lời mới"). */
  unreadCustomerMessages: number;
  /** Sent while signed in: replies also show under "Yêu cầu của tôi"; otherwise by email only. */
  hasAccount: boolean;
}

/** service_request_messages.sender and email_status (migration 035). */
export type MessageSender = "staff" | "customer";
export type MessageEmailStatus = "sent" | "failed" | "no_address";

/** One message of the conversation with the customer; internal notes are never messages. */
export interface ServiceRequestMessage {
  id: string;
  sender: string;
  authorName: string | null;
  body: string;
  /** Staff messages only. */
  emailStatus: string | null;
  createdAt: string;
}

export interface ServiceRequestNote {
  id: string;
  authorName: string;
  note: string;
  createdAt: string;
}

export interface ServiceRequestDetail {
  summary: ServiceRequestSummary;
  customerNote: string | null;
  /** Validated service-specific fields as stored; shown through describeDetails, never printed raw. */
  details: Record<string, unknown>;
  consentAt: string;
  notes: ServiceRequestNote[];
  messages: ServiceRequestMessage[];
}

/** Customer side ("Yêu cầu của tôi"): no notes, assignee or staff names. */
export interface MyServiceRequestSummary {
  id: string;
  code: string;
  serviceType: string;
  status: string;
  createdAt: string;
  unreadMessages: number;
  lastMessageAt: string | null;
}

export interface MyServiceRequestDetail {
  summary: MyServiceRequestSummary;
  customerNote: string | null;
  details: Record<string, unknown>;
  messages: ServiceRequestMessage[];
}

/** Response of POST /api/service-requests. */
export interface ServiceRequestCreated {
  code: string;
  serviceType: string;
  createdAt: string;
}
