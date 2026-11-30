import { FormControl, FormGroup } from '@angular/forms';
import { amount, nameOrCompany, requiredText, transferDescriptionWithCod } from './label-validators';

describe('nameOrCompany', () => {
  const party = (firstName: string, lastName: string, companyName: string) =>
    new FormGroup(
      { firstName: new FormControl(firstName), lastName: new FormControl(lastName), companyName: new FormControl(companyName) },
      { validators: nameOrCompany },
    );

  it('first + last name or a company name is enough', () => {
    expect(party('Jan', 'Testowy', '').get('firstName')?.errors).toBeNull();
    expect(party('', '', 'Firma').get('firstName')?.errors).toBeNull();
  });

  it('first name only, or nothing → error on the first name field', () => {
    expect(party('Jan', '', '').get('firstName')?.errors).toEqual({ nameOrCompany: true });
    expect(party('', '', '  ').get('firstName')?.errors).toEqual({ nameOrCompany: true });
  });
});

describe('amount', () => {
  const cod = amount(0.01, 9999.99);

  it.each(['', '23,10', '23.10', '9999,99', '0.01'])('%s is valid', (value) => {
    expect(cod(new FormControl(value))).toBeNull();
  });

  it('a number with more than 2 decimals', () => {
    expect(cod(new FormControl('1023,105'))).toEqual({ decimals: true });
    expect(cod(new FormControl('23,1055'))).toEqual({ decimals: true });
  });

  it('"23,105" looks like a thousands separator (2 digits , 3 digits) – rejected as ambiguous, as on the server', () => {
    expect(cod(new FormControl('23,105'))).toEqual({ number: true });
  });

  it('out of range', () => {
    expect(cod(new FormControl('0'))).toEqual({ range: { min: 0.01, max: 9999.99 } });
    expect(cod(new FormControl('10000'))).toEqual({ range: { min: 0.01, max: 9999.99 } });
  });

  it('not a plain number', () => {
    expect(cod(new FormControl('1,000'))).toEqual({ number: true });
    expect(cod(new FormControl('abc'))).toEqual({ number: true });
  });
});

describe('transferDescriptionWithCod', () => {
  const form = (codValue: string, description: string) =>
    new FormGroup(
      { cashOnDeliveryAmount: new FormControl(codValue), transferDescription: new FormControl(description) },
      { validators: transferDescriptionWithCod },
    );

  it('COD amount without a description → error on the description (API 121)', () => {
    expect(form('23,10', '').get('transferDescription')?.errors).toEqual({ requiredWithCod: true });
  });

  it('no COD, or COD with a description → no error', () => {
    expect(form('', '').get('transferDescription')?.errors).toBeNull();
    expect(form('23,10', 'Zamówienie 1').get('transferDescription')?.errors).toBeNull();
  });
});

describe('review fixes', () => {
  it('large 2-decimal amounts are valid (no floating-point false alarms)', () => {
    const pack = amount(0, 999_999);
    for (const v of ['131072,05', '131072.20', '999998,99', '500000,01']) {
      expect(pack(new FormControl(v)), v).toBeNull();
    }
  });

  it('requiredText: spaces only count as empty', () => {
    expect(requiredText(new FormControl('   '))).toEqual({ required: true });
    expect(requiredText(new FormControl(' a '))).toBeNull();
  });

  it('fixing the name in another field also clears the server error on the first name', () => {
    const group = new FormGroup(
      { firstName: new FormControl(''), lastName: new FormControl(''), companyName: new FormControl('') },
      { validators: nameOrCompany },
    );
    group.get('firstName')!.setErrors({ nameOrCompany: true, server: 'Wymagane imię i nazwisko lub nazwa firmy.' });

    group.get('companyName')!.setValue('Firma');

    expect(group.get('firstName')!.errors).toBeNull();
    expect(group.valid).toBe(true);
  });
});
