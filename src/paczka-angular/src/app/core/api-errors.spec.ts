import { HttpErrorResponse } from '@angular/common/http';
import { labelErrors, parseAmount, toControlPath } from './api-errors';

describe('toControlPath', () => {
  it('turns the C# path of a 400 into the form control path', () => {
    expect(toControlPath('Sender.Email')).toBe('sender.email');
    expect(toControlPath('Recipient.PhoneNumber')).toBe('recipient.phoneNumber');
    expect(toControlPath('TransferDescription')).toBe('transferDescription');
  });
});

describe('labelErrors', () => {
  const problem = (status: number, error: unknown) => new HttpErrorResponse({ status, error });

  it('400: every field error, as text keys', () => {
    const errors = labelErrors(problem(400, {
      errors: {
        'Sender.Email': ['Required.'],
        'Recipient.PhoneNumber': ['Incorrect phone number.'],
        'Sender.FirstName': ['At most 50 characters.'],
      },
    }));

    expect(errors).toEqual([
      { field: 'sender.email', message: { key: 'error.required' } },
      { field: 'recipient.phoneNumber', message: { key: 'error.phone' } },
      { field: 'sender.firstName', message: { key: 'error.tooLong', params: { max: '50' } } },
    ]);
  });

  it('422: the API code on its field', () => {
    expect(labelErrors(problem(422, { code: 'POINT_NOT_FOUND' })))
      .toEqual([{ field: 'pointCode', message: { key: 'error.unknownPoint' } }]);
    expect(labelErrors(problem(422, { code: 'RECIPIENT_NAME_REQUIRED' }))[0].field).toBe('recipient.firstName');
  });

  it('422 with an unknown code: whole-form message with the code', () => {
    expect(labelErrors(problem(422, { code: 'TOO_LONG' }))).toEqual([
      { field: null, message: { key: 'error.unknownCode', params: { code: 'TOO_LONG' } } },
    ]);
  });

  it('no connection and 503: one message for the form', () => {
    expect(labelErrors(problem(0, null))[0]).toEqual(expect.objectContaining({ field: null }));
    expect(labelErrors(problem(503, {}))[0].message).toEqual({ key: 'error.database' });
    expect(labelErrors(problem(422, { code: 'COD_NOT_AVAILABLE' }))).toEqual([{ field: 'cashOnDeliveryAmount', message: { key: 'error.codUnavailable' } }]);
    expect(labelErrors(problem(429, { code: 'RATE_LIMITED' }))).toEqual([{ field: null, message: { key: 'error.tooManyRequests' } }]);
  });
});

describe('parseAmount', () => {
  it.each([
    ['10.50', 10.5],
    ['10,50', 10.5],
    [' 1 000,5 ', 1000.5],
    ['100', 100],
    ['-3', -3],
  ])('%s → %s (dot or comma, spaces ignored)', (text, value) => {
    expect(parseAmount(text)).toBe(value);
  });

  it.each(['1,000', '1.000', '1.000,50', 'abc', '1e3'])('%s → NaN (ambiguous or not a number)', (text) => {
    expect(parseAmount(text)).toBeNaN();
  });

  it('empty → null', () => {
    expect(parseAmount('')).toBeNull();
    expect(parseAmount('   ')).toBeNull();
    expect(parseAmount(null)).toBeNull();
  });
});
