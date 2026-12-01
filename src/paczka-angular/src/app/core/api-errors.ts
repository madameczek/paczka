import { HttpErrorResponse } from '@angular/common/http';
import { ProblemDetails } from './models';

/** A problem with one form field (path like "sender.email") or with the whole form (field = null). */
export interface FieldError {
  field: string | null;
  message: string;
}

/**
 * API error code (422 `code`) → form field + Polish message.
 */
const CODES: Record<string, FieldError> = {
  RECIPIENT_PHONE_REQUIRED: { field: 'recipient.phoneNumber', message: 'Wymagany numer telefonu odbiorcy.' },
  POINT_REQUIRED: { field: 'pointCode', message: 'Wybierz punkt odbioru.' },
  RECIPIENT_NAME_REQUIRED: { field: 'recipient.firstName', message: 'Odbiorca: wymagane imię i nazwisko lub nazwa firmy.' },
  SENDER_EMAIL_REQUIRED: { field: 'sender.email', message: 'Wymagany e-mail nadawcy.' },
  SENDER_PHONE_REQUIRED: { field: 'sender.phoneNumber', message: 'Wymagany numer telefonu nadawcy.' },
  SENDER_CITY_REQUIRED: { field: 'sender.city', message: 'Wymagana miejscowość nadawcy.' },
  SENDER_STREET_REQUIRED: { field: 'sender.streetName', message: 'Wymagana ulica nadawcy.' },
  SENDER_BUILDING_REQUIRED: { field: 'sender.buildingNumber', message: 'Wymagany numer budynku nadawcy.' },
  SENDER_POSTCODE_REQUIRED: { field: 'sender.postCode', message: 'Wymagany kod pocztowy nadawcy.' },
  SENDER_NAME_REQUIRED: { field: 'sender.firstName', message: 'Nadawca: wymagane imię i nazwisko lub nazwa firmy.' },
  TRANSFER_DESCRIPTION_REQUIRED: { field: 'transferDescription', message: 'Przy pobraniu wymagany jest tytuł przelewu.' },
  COD_AMOUNT_INVALID: { field: 'cashOnDeliveryAmount', message: 'Nieprawidłowa kwota pobrania.' },
  RECIPIENT_PHONE_INVALID: { field: 'recipient.phoneNumber', message: 'Nieprawidłowy numer telefonu.' },
  DECLARED_VALUE_INVALID: { field: 'packValue', message: 'Nieprawidłowa wartość paczki.' },
  RECIPIENT_POSTCODE_INVALID: { field: 'recipient.postCode', message: 'Kod pocztowy musi mieć format 00-000.' },
  COD_AMOUNT_ZERO: { field: 'cashOnDeliveryAmount', message: 'Kwota pobrania nie może być zerowa.' },
  POINT_NOT_FOUND: { field: 'pointCode', message: 'Nieznany punkt odbioru.' },
  IDEMPOTENCY_KEY_REUSED: { field: null, message: 'Ta paczka została już wysłana z innymi danymi. Odśwież stronę i spróbuj ponownie.' },
};

/** The API's validation messages (English text = key) in Polish. */
const MESSAGES: Record<string, string> = {
  'Required.': 'Pole wymagane.',
  'Incorrect e-mail address.': 'Nieprawidłowy adres e-mail.',
  'Value out of range.': 'Wartość poza zakresem.',
  'Unknown value.': 'Nieznana wartość.',
  'At most 2 decimal places.': 'Maksymalnie 2 miejsca po przecinku.',
  'Incorrect phone number.': 'Nieprawidłowy numer telefonu.',
  'Postcode must have the format 00-000.': 'Kod pocztowy musi mieć format 00-000.',
  'First and last name or company name is required.': 'Wymagane imię i nazwisko lub nazwa firmy.',
  'Transfer description is required with cash on delivery.': 'Przy pobraniu wymagany jest tytuł przelewu.',
};

/** "Sender.Email" (C# path in the 400 ValidationProblem) → "sender.email" (form control path). */
export function toControlPath(key: string): string {
  return key
    .split('.')
    .map((part) => (part ? part[0].toLowerCase() + part.slice(1) : part))
    .join('.');
}

function polish(message: string): string {
  // "At most {1} characters." arrives formatted, e.g. "At most 50 characters."
  const tooLong = /^At most (\d+) characters\.$/.exec(message);
  return tooLong ? `Maksymalnie ${tooLong[1]} znaków.` : (MESSAGES[message] ?? message);
}

/**
 * Turns an HTTP error from POST /labels into field errors for the form:
 * 400 → every field error (our stricter rules, all at once); 422 → the API code on its field;
 * 0 / 5xx → one message for the whole form.
 */
export function labelErrors(error: HttpErrorResponse): FieldError[] {
  const problem = (error.error ?? {}) as ProblemDetails;
  if (error.status === 400 && problem.errors) {
    return Object.entries(problem.errors).flatMap(([key, messages]) =>
      messages.map((m) => ({ field: toControlPath(key), message: polish(m) })),
    );
  }
  if (error.status === 422 && problem.code) {
    return [CODES[problem.code] ?? { field: null, message: `Nie udało się utworzyć etykiety (kod ${problem.code}).` }];
  }
  if (error.status === 0) {
    return [{ field: null, message: 'Brak połączenia z serwisem etykiet. Sprawdź, czy API działa (http://localhost:5080).' }];
  }
  if (error.status === 503) {
    return [{ field: null, message: 'Baza danych jest niedostępna. Spróbuj ponownie później.' }];
  }
  return [{ field: null, message: 'Coś poszło nie tak. Spróbuj ponownie później.' }];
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
