import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, throwError } from 'rxjs';
import { HealthStatusDto, parseApiError } from '../models/scratch-item.models';

@Injectable({ providedIn: 'root' })
export class HealthApiService {
  private readonly http = inject(HttpClient);
  private readonly healthUrl = '/health';

  checkHealth(): Observable<HealthStatusDto> {
    return this.http
      .get<HealthStatusDto>(this.healthUrl)
      .pipe(catchError((err) => throwError(() => parseApiError(err))));
  }
}
