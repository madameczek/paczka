import { Routes } from '@angular/router';

/**
 * The three pages.
 * `loadComponent` = each page is its own small JavaScript file, loaded when first visited.
 */
export const routes: Routes = [
  { path: '', title: 'Punkty odbioru', loadComponent: () => import('./points/points-page').then((m) => m.PointsPage) },
  { path: 'labels/new', title: 'Nadaj paczkę', loadComponent: () => import('./labels/label-form-page').then((m) => m.LabelFormPage) },
  { path: 'labels/:parcelNumber', title: 'Etykieta', loadComponent: () => import('./labels/label-page').then((m) => m.LabelPage) },
  { path: '**', redirectTo: '' },
];
