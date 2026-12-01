import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ConfigStateService, LocalizationPipe } from '@abp/ng.core';
import { FormsModule } from '@angular/forms';
import { Confirmation, ConfirmationService } from '@abp/ng.theme.shared';
import type { ExternalProductDto, ProductoDto } from '../proxy/productos/models';
import { ProductoService } from '../proxy/productos/producto.service';
import { ExternalCatalogMetricsService } from '../proxy/productos/external-catalog-metrics.service';
import type { ExternalCatalogMetricsDto } from '../proxy/productos/models';

type SearchMode = 'text' | 'barcode';
type CatalogTab = 'external' | 'internal' | 'metrics';

@Component({
  selector: 'app-catalogo',
  imports: [FormsModule, LocalizationPipe, DatePipe, DecimalPipe],
  templateUrl: './catalogo.html',
  styleUrl: './catalogo.scss',
})
export class Catalogo {
  private readonly productoService = inject(ProductoService);
  private readonly metricsService = inject(ExternalCatalogMetricsService);
  private readonly configState = inject(ConfigStateService);
  private readonly confirmation = inject(ConfirmationService);
  readonly mode = signal<SearchMode>('text');
  readonly activeTab = signal<CatalogTab>('external');
  readonly isAdmin = computed(() =>
    this.configState.getOne('currentUser')?.roles?.includes('admin') ?? false,
  );
  readonly metrics = signal<ExternalCatalogMetricsDto | null>(null);
  readonly loadingMetrics = signal(false);
  readonly metricsError = signal(false);
  readonly internalProducts = signal<ProductoDto[]>([]);
  readonly internalCount = signal(0);
  readonly internalPage = signal(1);
  readonly internalPageSize = 10;
  readonly loadingInternal = signal(false);
  readonly deletingProductId = signal<string | null>(null);
  readonly internalErrorMessage = signal<string | null>(null);
  readonly results = signal<ExternalProductDto[]>([]);
  readonly selected = signal<ExternalProductDto | null>(null);
  readonly totalCount = signal(0);
  readonly page = signal(1);
  readonly pageSize = 10;
  readonly searching = signal(false);
  readonly loadingDetails = signal(false);
  readonly saving = signal(false);
  readonly searched = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly errorMessage = signal<string | null>(null);
  readonly saveMessageKey = signal<string | null>(null);
  readonly saveState = signal<'saved' | 'already-saved' | null>(null);
  query = '';
  barcode = '';

  get pageCount(): number { return Math.max(1, Math.ceil(this.totalCount() / this.pageSize)); }
  get internalPageCount(): number { return Math.max(1, Math.ceil(this.internalCount() / this.internalPageSize)); }

  setCatalogTab(tab: CatalogTab): void {
    if (tab === 'metrics' && !this.isAdmin()) return;
    this.activeTab.set(tab);
    if (tab === 'internal') this.loadInternalCatalog(1);
    if (tab === 'metrics') this.loadExternalMetrics();
  }

  loadExternalMetrics(): void {
    this.loadingMetrics.set(true);
    this.metricsError.set(false);
    this.metricsService.getLastHour({ skipHandleError: true }).subscribe({
      next: metrics => {
        this.metrics.set(metrics);
        this.loadingMetrics.set(false);
      },
      error: () => {
        this.metricsError.set(true);
        this.loadingMetrics.set(false);
      },
    });
  }

  changeInternalPage(offset: number): void {
    const nextPage = this.internalPage() + offset;
    if (nextPage < 1 || nextPage > this.internalPageCount) return;
    this.loadInternalCatalog(nextPage);
  }

  confirmDeleteInternalProduct(product: ProductoDto): void {
    if (!product.id || this.deletingProductId()) return;

    this.confirmation.warn('::Catalog:DeleteProductConfirmation', '::Catalog:DeleteProductTitle')
      .subscribe(status => {
        if (status !== Confirmation.Status.confirm) return;

        const productId = product.id!;
        this.internalErrorMessage.set(null);
        this.deletingProductId.set(productId);
        this.productoService.delete(productId, { skipHandleError: true }).subscribe({
          next: () => {
            this.deletingProductId.set(null);
            const remainingCount = Math.max(0, this.internalCount() - 1);
            if (this.internalProducts().length === 1 && this.internalPage() > 1) {
              this.internalCount.set(remainingCount);
              this.loadInternalCatalog(this.internalPage() - 1);
              return;
            }

            this.internalProducts.update(products => products.filter(item => item.id !== productId));
            this.internalCount.set(remainingCount);
          },
          error: error => {
            const message = this.toInternalErrorMessage(error, '::Catalog:DeleteFailed');
            this.internalErrorMessage.set(message);
            this.confirmation.error(message, '::Catalog:DeleteErrorTitle', {
              hideCancelBtn: true,
              yesText: '::Catalog:Close',
            }).subscribe();
            this.deletingProductId.set(null);
          },
        });
      });
  }

  loadInternalCatalog(page: number): void {
    this.loadingInternal.set(true);
    this.internalErrorMessage.set(null);
    this.internalPage.set(page);
    this.productoService.getList({
      skipCount: (page - 1) * this.internalPageSize,
      maxResultCount: this.internalPageSize,
    }).subscribe({
      next: response => {
        this.internalProducts.set(response.items ?? []);
        this.internalCount.set(response.totalCount ?? 0);
        this.loadingInternal.set(false);
      },
      error: error => {
        this.internalErrorMessage.set(this.toInternalErrorMessage(error, '::Catalog:InternalLoadFailed'));
        this.loadingInternal.set(false);
      },
    });
  }

  setMode(mode: SearchMode): void {
    this.mode.set(mode);
    this.results.set([]);
    this.selected.set(null);
    this.totalCount.set(0);
    this.searched.set(false);
    this.errorKey.set(null);
    this.errorMessage.set(null);
    this.saveMessageKey.set(null);
    this.saveState.set(null);
  }

  search(): void {
    this.errorKey.set(null);
    this.saveMessageKey.set(null);
    this.selected.set(null);
    this.searched.set(false);
    this.page.set(1);

    if (this.mode() === 'text') {
      const normalizedQuery = this.query
        .replace(/[^\p{L}\p{N}\s]/gu, ' ')
        .replace(/\s+/g, ' ')
        .trim();
      if (normalizedQuery.length < 2) {
        this.errorKey.set('::Catalog:QueryTooShort');
        return;
      }
      // Envía texto plano al buscador externo, nunca operadores o símbolos de consulta.
      this.query = normalizedQuery;
      this.searchByText();
      return;
    }

    const code = this.barcode.trim();
    if (!/^\d{8,14}$/.test(code)) {
      this.errorKey.set('::Catalog:InvalidBarcode');
      return;
    }

    this.searching.set(true);
    this.results.set([]);
    this.productoService.getExternal({ barcode: code }).subscribe({
      next: product => {
        const found = product?.code ? product : null;
        this.results.set(found ? [found] : []);
        this.selected.set(found);
        this.totalCount.set(found ? 1 : 0);
        this.searched.set(true);
        this.searching.set(false);
      },
      error: error => {
        this.setApiError('::Catalog:SearchFailed', error);
        this.searched.set(true);
        this.searching.set(false);
      },
    });
  }

  openDetails(product: ExternalProductDto): void {
    if (!product.code) {
      this.errorKey.set('::Catalog:MissingBarcode');
      return;
    }
    // El resultado de búsqueda ya trae los datos disponibles: mostramos el panel
    // enseguida y luego lo completamos con la consulta específica por código.
    this.selected.set(product);
    this.loadingDetails.set(true);
    this.errorKey.set(null);
    this.errorMessage.set(null);
    this.saveMessageKey.set(null);
    this.saveState.set(null);
    requestAnimationFrame(() => {
      document.getElementById('catalog-detail')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    });
    this.productoService.getExternal({ barcode: product.code }).subscribe({
      next: details => {
        this.selected.set(details ?? product);
        this.loadingDetails.set(false);
      },
      error: error => {
        this.setApiError('::Catalog:DetailFailed', error);
        this.loadingDetails.set(false);
      },
    });
  }

  saveSelected(): void {
    const product = this.selected();
    if (!product?.code) {
      this.errorKey.set('::Catalog:MissingBarcode');
      return;
    }
    this.saving.set(true);
    this.errorKey.set(null);
    this.errorMessage.set(null);
    this.saveMessageKey.set(null);
    this.productoService.saveExternal({ barcode: product.code }).subscribe({
      next: result => {
        this.saveState.set(result.yaExistia ? 'already-saved' : 'saved');
        this.saveMessageKey.set(result.yaExistia ? '::Catalog:AlreadySaved' : '::Catalog:Saved');
        this.selected.update(current => current ? { ...current, isAlreadySaved: true } : current);
        this.results.update(items => items.map(item => item.code === product.code
          ? { ...item, isAlreadySaved: true }
          : item));
        this.saving.set(false);
      },
      error: error => {
        this.setApiError('::Catalog:SaveFailed', error);
        this.saving.set(false);
      },
    });
  }

  changePage(offset: number): void {
    const nextPage = this.page() + offset;
    if (nextPage < 1 || nextPage > this.pageCount) return;
    this.page.set(nextPage);
    this.searchByText();
  }

  private setApiError(fallbackKey: string, error: unknown): void {
    const response = error as { error?: { error?: { message?: string } } };
    const serverMessage = response?.error?.error?.message;
    if (serverMessage?.startsWith('Catalog:')) {
      this.errorKey.set(`::${serverMessage}`);
      this.errorMessage.set(null);
      return;
    }
    this.errorKey.set(fallbackKey);
    this.errorMessage.set(serverMessage ?? null);
  }

  private toInternalErrorMessage(error: unknown, fallbackKey: string): string {
    const response = error as { error?: { error?: { message?: string } } };
    const serverMessage = response?.error?.error?.message;
    if (serverMessage?.startsWith('Catalog:')) return `::${serverMessage}`;
    return serverMessage ?? fallbackKey;
  }

  private searchByText(): void {
    this.searching.set(true);
    this.searched.set(false);
    this.errorKey.set(null);
    this.errorMessage.set(null);
    this.selected.set(null);
    this.saveMessageKey.set(null);
    this.productoService.searchExternal({
      query: this.query.trim(), page: this.page(), pageSize: this.pageSize,
    }).subscribe({
      next: response => {
        this.results.set(response.items ?? []);
        this.totalCount.set(response.totalCount ?? 0);
        this.searched.set(true);
        this.searching.set(false);
      },
      error: error => {
        this.setApiError('::Catalog:SearchFailed', error);
        this.searched.set(true);
        this.searching.set(false);
      },
    });
  }
}


