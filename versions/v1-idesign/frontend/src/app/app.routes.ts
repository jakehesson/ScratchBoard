import { Routes } from '@angular/router';
import { BoardPageComponent } from './features/board/board-page.component';

export const routes: Routes = [
  { path: '', component: BoardPageComponent },
  { path: '**', redirectTo: '' }
];
