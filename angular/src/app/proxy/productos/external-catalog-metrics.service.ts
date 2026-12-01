import { Injectable, inject } from '@angular/core';
import { RestService, Rest } from '@abp/ng.core';
import type { ExternalCatalogMetricsDto } from './models';

@Injectable({ providedIn: 'root' })
export class ExternalCatalogMetricsService {
  private readonly restService = inject(RestService);

  getLastHour = (config?: Partial<Rest.Config>) =>
    this.restService.request<unknown, ExternalCatalogMetricsDto>({
      method: 'GET',
      url: '/api/app/external-catalog-metrics/last-hour',
    }, { apiName: 'Default', ...config });
}
