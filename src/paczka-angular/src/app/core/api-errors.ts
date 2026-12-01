import { HttpErrorResponse } from '@angular/common/http';
import { Message, TextKey } from './i18n/i18n';
import { ProblemDetails } from './models';

/** A problem with one form field (path like "sender.email") or with the whole form (field = null). */
export interface FieldError {
  field: string | null;
  message: Message;
}

/** API error code (422 `code`) → form field + text key. */
const CODES: Record<string, { field: string | null; key: TextKey }> = {
  RECIPIENT_PHONE_REQUIRED: { field: 'recipient.phoneNumber', key: 'error.recipientPhoneRequired' },
  POINT_REQUIRED: { field: 'pointCode', key: 'error.pointRequired' },
  RECIPIENT_NAME_REQUIRED: { field: 'recipient.firstName', key: 'error.recipientName' },
  SENDER_EMAIL_REQUIRED: { field: 'sender.email', key: 'error.senderEmail' },
  SENDER_PHONE_REQUIRED: { field: 'sender.phoneNumber', key: 'error.senderPhone' },
  SENDER_CITY_REQUIRED: { field: 'sender.city', key: 'error.senderCity' },
  SENDER_STREET_REQUIRED: { field: 'sender.streetName', key: 'error.senderStreet' },
  SENDER_BUILDING_REQUIRED: { field: 'sender.buildingNumber', key: 'error.senderBuilding' },
  SENDER_POSTCODE_REQUIRED: { field: 'sender.postCode', key: 'error.senderPostCode' },
  SENDER_NAME_REQUIRED: { field: 'sender.firstName', key: 'error.senderName' },
  TRANSFER_DESCRIPTION_REQUIRED: { field: 'transferDescription', key: 'error.transferDescription' },
  COD_AMOUNT_INVALID: { field: 'cashOnDeliveryAmount', key: 'error.codInvalid' },
  RECIPIENT_PHONE_INVALID: { field: 'recipient.phoneNumber', key: 'error.phone' },
  DECLARED_VALUE_INVALID: { field: 'packValue', key: 'error.packValue' },
  RECIPIENT_POSTCODE_INVALID: { field: 'recipient.postCode', key: 'error.postCode' },
  COD_AMOUNT_ZERO: { field: 'cashOnDeliveryAmount', key: 'error.codZero' },
  POINT_NOT_FOUND: { field: 'pointCode', key: 'error.unknownPoint' },
  COD_NOT_AVAILABLE: { field: 'cashOnDeliveryAmount', key: 'error.codUnavailable' },
  IDEMPOTENCY_KEY_REUSED: { field: null, key: 'error.keyReused' },
};

/** The API's validation messages (always English) → text keys. */
const MESSAGES: Record<string, TextKey> = {
  'Required.': 'error.required',
  'Incorrect e-mail address.': 'error.email',
  'Value out of range.': 'error.range',
  'Unknown value.': 'error.unknownValue',
  'At most 2 decimal places.': 'error.decimals',
  'Incorrect phone number.': 'error.phone',
  'Postcode must have the format 00-000.': 'error.postCode',
  'First and last name or company name is required.': 'error.nameOrCompany',
  'Transfer description is required with cash on delivery.': 'error.transferDescription',
};

/** "Sender.Email" (C# path in the 400 ValidationProblem) → "sender.email" (form control path). */
export function toControlPath(key: string): string {
  return key
    .split('.')
    .map((part) => (part ? part[0].toLowerCase() + part.slice(1) : part))
    .join('.');
}

function toMessage(text: string): Message {
  // "At most {1} characters." arrives formatted, e.g. "At most 50 characters."
  const tooLong = /^At most (\d+) characters\.$/.exec(text);
  if (tooLong) return { key: 'error.tooLong', params: { max: tooLong[1] } };
  return MESSAGES[text] ? { key: MESSAGES[text] } : { key: 'error.raw', params: { text } };
}

/**
 * Turns an HTTP error from POST /labels into field errors for the form:
 * 400 → every field error (our stricter rules, all at once); 422 → the API code on its field;
 * 0 / 429 / 5xx → one message for the whole form.
 */
export function labelErrors(error: HttpErrorResponse): FieldError[] {
  const problem = (error.error ?? {}) as ProblemDetails;
  if (error.status === 400 && problem.errors) {
    return Object.entries(problem.errors).flatMap(([key, messages]) =>
      messages.map((m) => ({ field: toControlPath(key), message: toMessage(m) })),
    );
  }
  if (error.status === 422 && problem.code) {
    const known = CODES[problem.code];
    return [
      known
        ? { field: known.field, message: { key: known.key } }
        : { field: null, message: { key: 'error.unknownCode', params: { code: problem.code } } },
    ];
  }
  if (error.status === 0) {
    return [{ field: null, message: { key: 'error.noConnection' } }];
  }
  if (error.status === 429) {
    return [{ field: null, message: { key: 'error.tooManyRequests' } }];
  }
  if (error.status === 503) {
    return [{ field: null, message: { key: 'error.database' } }];
  }
  return [{ field: null, message: { key: 'error.general' } }];
}

/**
 * An amount typed by a person: "10.50" and "10,50" both mean 10.5, spaces ignored; "1,000" / "1.000" is ambiguous
 * (thousand or one?) and rejected – the same rules as the server.
 * Returns null for empty input, NaN for something that is not a plain number.
 */
export function parseAmount(text: string | null | undefined): number | null {
  const value = (text ?? '').replace(/\s/g, '');
  if (value === '') {
    return null;
  }
  if (!/^-?[0-9]+([.,][0-9]+)?$/.test(value) || /^-?[0-9]{1,3}[.,][0-9]{3}$/.test(value)) {
    return Number.NaN;
  }
  return Number(value.replace(',', '.'));
}
