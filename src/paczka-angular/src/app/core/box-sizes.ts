import { BoxSize } from './models';

export interface SizeCard {
  size: BoxSize;
  dimensions: string;
  /** kg */
  maxWeight: number;
  /** PLN */
  price: number;
}

/** The same values as SizeCards.cs in the API. */
export const SIZE_CARDS: SizeCard[] = [
  { size: 'S', dimensions: '8 × 38 × 60 cm', maxWeight: 5, price: 11.9 },
  { size: 'M', dimensions: '19 × 38 × 60 cm', maxWeight: 15, price: 13.9 },
  { size: 'L', dimensions: '38 × 38 × 60 cm', maxWeight: 25, price: 16.9 },
];

export const sizeCard = (size: BoxSize): SizeCard => SIZE_CARDS.find((c) => c.size === size)!;
