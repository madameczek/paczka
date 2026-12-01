import { Component, computed, inject, input } from '@angular/core';
import { sizeCard } from '../core/box-sizes';
import { I18n, TextKey } from '../core/i18n/i18n';
import { LabelRequest, Party, Point } from '../core/models';

/** Step 2: everything that will be sent, read only. */
@Component({
  selector: 'app-label-summary',
  template: `
    <div class="row g-3">
      <div class="col-md-6">
        <section class="card h-100" aria-labelledby="summary-parcel"><div class="card-body">
          <h3 class="h6" id="summary-parcel">{{ t('form.parcel') }}</h3>
          <div data-testid="summary-size">{{ t('form.sizeCard', { size: card().size, dimensions: card().dimensions, weight: card().maxWeight, price: money(card().price) }) }}</div>
          <div>{{ t('summary.packValue', { amount: money(request().packValue) }) }}</div>
          @if (request().insurance) { <div>{{ t('form.insurance') }}</div> }
          @if (request().cashOnDeliveryAmount; as cod) {
            <div>{{ t('summary.cod', { amount: money(cod) }) }}</div>
            <div>{{ t('form.transferDescription') }}: {{ request().transferDescription }}</div>
          }
          @if (request().orderReference; as reference) { <div>{{ t('form.orderReference') }}: {{ reference }}</div> }
        </div></section>
      </div>
      <div class="col-md-6">
        <section class="card h-100" aria-labelledby="summary-point"><div class="card-body">
          <h3 class="h6" id="summary-point">{{ t('form.point') }}</h3>
          <div><code>{{ point().pointCode }}</code></div>
          <div>{{ point().streetName }} {{ point().buildingNumber }}, {{ point().zipCode }} {{ point().city }}</div>
          @if (point().openingHours; as hours) { <div class="small text-body-secondary">{{ hours }}</div> }
        </div></section>
      </div>
      @for (p of parties(); track p.key) {
        <div class="col-md-6">
          <section class="card h-100" [attr.aria-labelledby]="'summary-' + p.key"><div class="card-body text-break">
            <h3 class="h6" [id]="'summary-' + p.key">{{ t(p.title) }}</h3>
            @for (line of lines(p.party); track $index) { <div>{{ line }}</div> }
          </div></section>
        </div>
      }
    </div>
  `,
})
export class LabelSummary {
  private readonly i18n = inject(I18n);
  protected readonly t = this.i18n.t;
  protected readonly money = this.i18n.money;
  readonly request = input.required<LabelRequest>();
  readonly point = input.required<Point>();

  protected readonly card = computed(() => sizeCard(this.request().boxSize));
  protected readonly parties = computed((): { key: string; title: TextKey; party: Party }[] => [
    { key: 'recipient', title: 'form.recipient', party: this.request().recipient },
    { key: 'sender', title: 'form.sender', party: this.request().sender },
  ]);

  /** Name, company, address and contact lines; empty ones left out. */
  protected lines(p: Party): string[] {
    const join = (separator: string, ...parts: (string | null | undefined)[]) => parts.filter(Boolean).join(separator);
    return [
      join(' ', p.firstName, p.lastName),
      p.companyName,
      join(' / ', join(' ', p.streetName, p.buildingNumber), p.flatNumber),
      join(' ', p.postCode, p.city),
      p.email,
      p.phoneNumber,
    ].filter((line): line is string => !!line);
  }
}
