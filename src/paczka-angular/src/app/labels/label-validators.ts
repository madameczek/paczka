import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';
import { parseAmount } from '../core/api-errors';

// The same rules as the DTO attributes in Paczka.Contracts (arch §1.3) – caught in the browser before sending;
// the server checks again and its 400 / 422 answers are shown on the same fields.

export const POSTCODE = /^[0-9]{2}-[0-9]{3}$/;
export const PHONE = /^\+?[0-9][0-9 \-]{5,18}$/;

/** On a party group: first + last name, or a company name (API 105 / 117). Error shown on firstName. */
export const nameOrCompany: ValidatorFn = (group: AbstractControl): ValidationErrors | null => {
  const v = group.value as { firstName?: string; lastName?: string; companyName?: string };
  const has = (s?: string) => !!s && s.trim() !== '';
  const ok = has(v.companyName) || (has(v.firstName) && has(v.lastName));
  const first = group.get('firstName');
  if (first) {
    const { nameOrCompany: _, server: __, ...rest } = first.errors ?? {};
    first.setErrors(ok ? (Object.keys(rest).length ? rest : null) : { ...rest, nameOrCompany: true });
  }
  return null;
};

/** Required text: spaces only count as empty (Validators.required accepts "   "). */
export const requiredText: ValidatorFn = (control: AbstractControl): ValidationErrors | null =>
  String(control.value ?? '').trim() === '' ? { required: true } : null;

/** An amount field: a plain number (dot or comma), at most 2 decimals, inside [min, max]. Empty = no value. */
export function amount(min: number, max: number): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const n = parseAmount(control.value as string);
    if (n === null) return null;
    if (Number.isNaN(n)) return { number: true };
    // decimals counted in the text – n * 100 is not exact in floating point (131072,05 * 100 = 13107204.999…)
    const fraction = (control.value as string).replace(/\s/g, '').split(/[.,]/)[1];
    if (fraction && fraction.length > 2) return { decimals: true };
    if (n < min || n > max) return { range: { min, max } };
    return null;
  };
}

/** On the form: a COD amount needs a transfer description (API 121). Error shown on transferDescription. */
export const transferDescriptionWithCod: ValidatorFn = (form: AbstractControl): ValidationErrors | null => {
  const cod = parseAmount(form.get('cashOnDeliveryAmount')?.value as string);
  const description = form.get('transferDescription');
  if (!description) return null;
  const needed = cod !== null && !Number.isNaN(cod) && !(description.value as string)?.trim();
  const { requiredWithCod: _, server: __, ...rest } = description.errors ?? {};
  description.setErrors(needed ? { ...rest, requiredWithCod: true } : Object.keys(rest).length ? rest : null);
  return null;
};

/** Polish message for the first error of a control (client rules or the server's text). */
export function errorMessage(errors: ValidationErrors | null | undefined): string | null {
  if (!errors) return null;
  if (errors['server']) return errors['server'] as string;
  if (errors['required']) return 'Pole wymagane.';
  if (errors['nameOrCompany']) return 'Wymagane imię i nazwisko lub nazwa firmy.';
  if (errors['requiredWithCod']) return 'Przy pobraniu wymagany jest tytuł przelewu.';
  if (errors['email']) return 'Nieprawidłowy adres e-mail.';
  if (errors['maxlength']) return `Maksymalnie ${(errors['maxlength'] as { requiredLength: number }).requiredLength} znaków.`;
  if (errors['postcode']) return 'Kod pocztowy musi mieć format 00-000.';
  if (errors['phone']) return 'Nieprawidłowy numer telefonu.';
  if (errors['number']) return 'Wpisz liczbę, np. 1000 lub 99,50.';
  if (errors['decimals']) return 'Maksymalnie 2 miejsca po przecinku.';
  if (errors['range']) return 'Wartość poza zakresem.';
  if (errors['unknownPoint']) return 'Nieznany punkt odbioru.';
  return 'Nieprawidłowa wartość.';
}
