import { Point } from '../core/models';
import { isInside } from './points-browser';

describe('isInside (list follows the map)', () => {
  const area = { south: 50.0, west: 19.9, north: 50.1, east: 20.0 };
  const point = (latitude: number | null, longitude: number | null) => ({ latitude, longitude }) as Point;

  it('inside and on the edge → visible', () => {
    expect(isInside(point(50.05, 19.95), area)).toBe(true);
    expect(isInside(point(50.0, 20.0), area)).toBe(true);
  });

  it('outside → hidden', () => {
    expect(isInside(point(50.2, 19.95), area)).toBe(false);
    expect(isInside(point(50.05, 19.8), area)).toBe(false);
  });

  it('no coordinates → not on the map, so not visible', () => {
    expect(isInside(point(null, null), area)).toBe(false);
  });
});
