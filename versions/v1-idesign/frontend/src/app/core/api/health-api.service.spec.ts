import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ApiError, HealthStatusDto } from '../models/scratch-item.models';
import { HealthApiService } from './health-api.service';

describe('HealthApiService', () => {
  let service: HealthApiService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(HealthApiService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('calls relative GET /health and returns Healthy status', () => {
    const payload: HealthStatusDto = {
      status: 'Healthy',
      checks: { database: 'Healthy' },
      timestampUtc: '2026-12-16T06:15:00.0000000Z'
    };

    let result: HealthStatusDto | undefined;
    service.checkHealth().subscribe((res) => (result = res));

    const req = httpMock.expectOne('/health');
    expect(req.request.method).toBe('GET');
    req.flush(payload);
    expect(result).toEqual(payload);
  });

  it('maps 503 Unhealthy response into isUnavailable ApiError', () => {
    let errorResult: ApiError | undefined;
    service.checkHealth().subscribe({
      error: (err: ApiError) => (errorResult = err)
    });

    const req = httpMock.expectOne('/health');
    req.flush(
      {
        status: 'Unhealthy',
        checks: { database: 'Unhealthy' },
        timestampUtc: '2026-12-16T06:15:00.0000000Z'
      },
      { status: 503, statusText: 'Service Unavailable' }
    );

    expect(errorResult?.isUnavailable).toBeTrue();
    expect(errorResult?.status).toBe(503);
    expect(errorResult?.title).toContain('Unhealthy');
  });
});
