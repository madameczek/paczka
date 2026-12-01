import { Route, Routes } from '@angular/router';
import { TextKey } from './core/i18n/i18n';

/** Checks the key at compile time. */
const key = (k: TextKey): Route['title'] => k;

/**
 * The three pages. A title is a text key, translated by TranslatedTitle (core/i18n).
 * `loadComponent` = each page is its own small JavaScript file, loaded when first visited.
 */
export const routes: Routes = [
  { path: '', title: key('title.points'), loadComponent: () => import('./points/points-page').then((m) => m.PointsPage) },
  { path: 'labels/new', title: key('title.form'), loadComponent: () => import('./labels/label-form-page').then((m) => m.LabelFormPage) },
  { path: 'labels/:parcelNumber', title: key('title.label'), loadComponent: () => import('./labels/label-page').then((m) => m.LabelPage) },
  { path: '**', redirectTo: '' },
];
