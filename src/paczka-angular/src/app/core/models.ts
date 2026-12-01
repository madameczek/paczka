// Shapes of the REST API (/api/v1, arch §3.4) – the C# DTOs in Paczka.Contracts, as camelCase JSON.

export type BoxSize = 'S' | 'M' | 'L';

export interface Point {
  pointCode: string;
  pointId: number;
  city: string;
  district?: string | null;
  province?: string | null;
  zipCode?: string | null;
  streetName?: string | null;
  buildingNumber?: string | null;
  latitude?: number | null;
  longitude?: number | null;
  openingHours?: string | null;
  location?: string | null;
  cashOnDelivery: boolean;
  available: boolean;
}

export interface Party {
  firstName?: string | null;
  lastName?: string | null;
  companyName?: string | null;
  email?: string | null;
  phoneNumber?: string | null;
  streetName?: string | null;
  buildingNumber?: string | null;
  flatNumber?: string | null;
  city?: string | null;
  postCode?: string | null;
}

export interface LabelRequest {
  pointCode: string;
  sender: Party;
  recipient: Party;
  boxSize: BoxSize;
  /** PLN */
  packValue: number;
  /** PLN; null = no cash on delivery */
  cashOnDeliveryAmount?: number | null;
  transferDescription?: string | null;
  insurance: boolean;
  orderReference?: string | null;
}

/** A label (201 Created, or GET /labels/{parcelNumber}). */
export interface LabelResponse {
  parcelNumber: string;
  /** Secret that opens the label again. */
  token: string;
  /** PLN */
  price: number;
  /** base64 */
  pdf: string;
  pointCode: string;
  pointId: number;
}

/** RFC 7807 problem details as the API sends them (400 with `errors`, 422 with `code`). */
export interface ProblemDetails {
  status?: number;
  title?: string;
  detail?: string;
  code?: string;
  errors?: Record<string, string[]>;
}
