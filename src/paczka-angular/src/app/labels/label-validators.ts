import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';
import { parseAmount } from '../core/api-errors';
import { Message } from '../core/i18n/i18n';

// The same rules as the DTO attributes in Paczka.Contracts – caught in the browser before sending;
// the server checks again and its 400 / 422 answers are shown on the same fields.

export const POSTCODE = /^[0-9]{2}-[0-9]{3}$/;
export const PHONE = /^\+?[0-9][0-9 \-]{5,18}$/;

/** On a party group: first + last name, or a company name. Error shown on firstName. */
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

/** A COD amount needs a point that offers it. `offered` is asked at every check; undefined = no point chosen yet. */
export function codOffered(offered: () => boolean | undefined): ValidatorFn {
  return (control: AbstractControl) => (offered() === false && (control.value as string)?.trim() ? { codUnavailable: true } : null);
}

/** On the form: a COD amount needs a transfer description. Error shown on transferDescription. */
export const transferDescriptionWithCod: ValidatorFn = (form: AbstractControl): ValidationErrors | null => {
  const cod = parseAmount(form.get('cashOnDeliveryAmount')?.value as string);
  const description = form.get('transferDescription');
  if (!description) return null;
  const needed = cod !== null && !Number.isNaN(cod) && !(description.value as string)?.trim();
  const { requiredWithCod: _, server: __, ...rest } = description.errors ?? {};
  description.setErrors(needed ? { ...rest, requiredWithCod: true } : Object.keys(rest).length ? rest : null);
  return null;
};

/** Message for the first error of a control (client rules or the server's answer). */
export function errorMessage(errors: ValidationErrors | null | undefined): Message | null {
  if (!errors) return null;
  if (errors['server']) return errors['server'] as Message;
  if (errors['required']) return { key: 'error.required' };
  if (errors['nameOrCompany']) return { key: 'error.nameOrCompany' };
  if (errors['requiredWithCod']) return { key: 'error.transferDescription' };
  if (errors['email']) return { key: 'error.email' };
  if (errors['maxlength']) return { key: 'error.tooLong', params: { max: (errors['maxlength'] as { requiredLength: number }).requiredLength } };
  if (errors['postcode']) return { key: 'error.postCode' };
  if (errors['phone']) return { key: 'error.phone' };
  if (errors['codUnavailable']) return { key: 'error.codUnavailable' };
  if (errors['number']) return { key: 'error.number' };
  if (errors['decimals']) return { key: 'error.decimals' };
  if (errors['range']) return { key: 'error.range' };
  if (errors['unknownPoint']) return { key: 'error.unknownPoint' };
  return { key: 'error.invalid' };
}
