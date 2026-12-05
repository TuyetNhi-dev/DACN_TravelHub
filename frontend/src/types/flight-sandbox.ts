export interface DuffelSandboxSegment {
  airline: string;
  flightNumber: string;
  originCode: string;
  originName: string;
  destinationCode: string;
  destinationName: string;
  departingAt: string;
  arrivingAt: string;
}

export interface DuffelSandboxSlice {
  originCode: string;
  originName: string;
  destinationCode: string;
  destinationName: string;
  segments: DuffelSandboxSegment[];
}

export interface DuffelSandboxOffer {
  offerId: string;
  airline: string;
  totalAmount: number;
  currency: string;
  slices: DuffelSandboxSlice[];
}

export interface DuffelSandboxSearchResult {
  isTestMode: boolean;
  notice: string;
  offers: DuffelSandboxOffer[];
}
