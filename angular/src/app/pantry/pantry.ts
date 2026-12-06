import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, Injector, signal } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, ValidatorFn, Validators } from '@angular/forms';
import { ListService, LocalizationPipe, PagedResultDto } from '@abp/ng.core';
import { NgxDatatableModule } from '@swimlane/ngx-datatable';
import {
  Confirmation,
  ConfirmationService,
  NgxDatatableDefaultDirective,
  NgxDatatableListDirective,
} from '@abp/ng.theme.shared';
import { ItemDespensaDto, ItemDespensaService } from '../proxy/despensas';
import { asCalendarDate } from './pantry-date';
import { ProductoDto } from '../proxy/productos/models';
import { ProductoService } from '../proxy/productos/producto.service';

const quantityUnitPairValidator: ValidatorFn = (group: AbstractControl): ValidationErrors | null => {
  const quantity = group.get('cantidad')?.value;
  const unit = group.get('unidad')?.value?.trim();
  return (quantity === null || quantity === undefined) === !unit ? null : { quantityUnitPair: true };
};

const validCalendarDate: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  if (!control.value) return null;
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(control.value);
  if (!match) return { invalidDate: true };
  const year = Number(match[1]);
  const month = Number(match[2]);
  const day = Number(match[3]);
  const parsed = new Date(year, month - 1, day);
  return parsed.getFullYear() === year && parsed.getMonth() === month - 1 && parsed.getDate() === day
    ? null
    : { invalidDate: true };
};

@Component({
  selector: 'app-pantry',
  imports: [
    DatePipe,
    LocalizationPipe,
    NgxDatatableModule,
    NgxDatatableDefaultDirective,
    NgxDatatableListDirective,
    ReactiveFormsModule,
  ],
  templateUrl: './pantry.html',
  styleUrl: './pantry.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [ListService],
})
export class Pantry {
  readonly list = inject(ListService);
  private readonly injector = inject(Injector);
  private readonly itemDespensaService = inject(ItemDespensaService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly confirmation = inject(ConfirmationService);
  readonly editOpen = signal(false);
  readonly saving = signal(false);
  readonly pendingItemId = signal<string | null>(null);
  readonly editingItem = signal<ItemDespensaDto | null>(null);
  readonly editError = signal<string | null>(null);
  readonly actionError = signal<string | null>(null);
  readonly editForm = this.formBuilder.group(
    {
      cantidad: [null as number | null, [Validators.min(0)]],
      unidad: ['', [Validators.maxLength(20)]],
      fechaVencimiento: ['', [validCalendarDate]],
      nota: ['', [Validators.maxLength(250)]],
    },
    { validators: quantityUnitPairValidator },
  );


  private readonly productoService = inject(ProductoService);

  readonly addOpen = signal(false);
  readonly adding = signal(false);
  readonly loadingSavedProducts = signal(false);
  readonly savedProducts = signal<ProductoDto[]>([]);
  readonly addError = signal<string | null>(null);

  readonly addForm = this.formBuilder.group(
    {
      idProducto: ['', Validators.required],
      cantidad: [null as number | null, [Validators.min(0)]],
      unidad: ['', [Validators.maxLength(20)]],
      fechaVencimiento: ['', [validCalendarDate]],
      nota: ['', [Validators.maxLength(250)]],
    },
    { validators: quantityUnitPairValidator },
  );

  private readonly listQuery = toSignal(this.list.query$, {
    initialValue: { skipCount: 0, maxResultCount: 10, sorting: '' },
    injector: this.injector,
  });

  readonly itemsResource = rxResource<
    PagedResultDto<ItemDespensaDto>,
    { skipCount: number; maxResultCount: number; sorting: string }
  >({
    params: () => this.listQuery(),
    stream: ({ params }) => this.itemDespensaService.getList(params, { skipHandleError: true }),
    defaultValue: { items: [], totalCount: 0 },
    injector: this.injector,
  });

  readonly preferenceReviewItems = computed(() =>
    (this.itemsResource.value()?.items ?? []).filter(
      item =>
        (item.matchedPreferences?.length ?? 0) > 0 ||
        item.preferenceDataAvailable !== true,
    ),
  );

  retry(): void {
    this.list.get();
  }

  openEdit(item: ItemDespensaDto): void {
    this.editingItem.set(item);
    this.editError.set(null);
    this.editForm.reset({
      cantidad: item.cantidad ?? null,
      unidad: item.unidad ?? '',
      fechaVencimiento: item.fechaVencimiento?.slice(0, 10) ?? '',
      nota: item.nota ?? '',
    });
    this.editOpen.set(true);
  }

  openAdd(): void {
    this.addError.set(null);
    this.addForm.reset({
      idProducto: '',
      cantidad: null,
      unidad: '',
      fechaVencimiento: '',
      nota: '',
    });
    this.addOpen.set(true);
    this.loadingSavedProducts.set(true);

    this.productoService.getList({
      skipCount: 0,
      maxResultCount: 100,
      sorting: 'nombre',
    }, { skipHandleError: true }).subscribe({
      next: response => {
        this.savedProducts.set(response.items ?? []);
        this.loadingSavedProducts.set(false);
      },
      error: () => {
        this.addError.set('::Pantry:ActionError');
        this.loadingSavedProducts.set(false);
      },
    });
  }

  closeAdd(): void {
    if (this.adding()) return;
    this.addOpen.set(false);
    this.addError.set(null);
  }

  saveNewItem(): void {
    if (this.addForm.invalid || this.adding()) {
      this.addForm.markAllAsTouched();
      return;
    }

    const value = this.addForm.getRawValue();

    this.adding.set(true);
    this.addError.set(null);

    this.itemDespensaService.create({
      idProducto: value.idProducto!,
      cantidad: value.cantidad,
      unidad: value.cantidad === null ? null : value.unidad?.trim() || null,
      fechaVencimiento: value.fechaVencimiento || null,
      nota: value.nota?.trim() || null,
    }, { skipHandleError: true }).subscribe({
      next: () => {
        this.adding.set(false);
        this.addOpen.set(false);
        this.list.get();
      },
      error: () => {
        // El formulario sigue abierto y conserva lo ingresado.
        this.adding.set(false);
        this.addError.set('::Pantry:ActionError');
      },
    });
  }

  closeEdit(): void {
    if (this.saving()) return;
    this.editOpen.set(false);
    this.editError.set(null);
  }

  saveEdit(): void {
    const item = this.editingItem();
    if (!item?.id || this.editForm.invalid || this.saving()) {
      this.editForm.markAllAsTouched();
      return;
    }

    const value = this.editForm.getRawValue();
    this.saving.set(true);
    this.editError.set(null);
    this.itemDespensaService.update(item.id, {
      cantidad: value.cantidad,
      unidad: value.cantidad === null ? null : value.unidad?.trim() || null,
      fechaVencimiento: value.fechaVencimiento || null,
      nota: value.nota?.trim() ?? '',
    }, { skipHandleError: true }).subscribe({
      next: () => {
        this.saving.set(false);
        this.editOpen.set(false);
        this.list.get();
      },
      error: error => {
        this.saving.set(false);
        this.editError.set(this.serverError(error));
      },
    });
  }

  markConsumed(item: ItemDespensaDto): void {
    if (!item.id || item.estaConsumido || this.pendingItemId()) return;
    this.actionError.set(null);
    this.pendingItemId.set(item.id);
    this.itemDespensaService.markAsConsumed(item.id, { skipHandleError: true }).subscribe({
      next: () => {
        this.pendingItemId.set(null);
        this.list.get();
      },
      error: error => {
        this.pendingItemId.set(null);
        this.actionError.set(this.serverError(error));
      },
    });
  }

  confirmDelete(item: ItemDespensaDto): void {
    if (!item.id || this.pendingItemId()) return;
    this.confirmation.warn('::Pantry:DeleteConfirmation', '::Pantry:DeleteTitle').subscribe(status => {
      if (status !== Confirmation.Status.confirm) return;
      this.actionError.set(null);
      this.pendingItemId.set(item.id!);
      this.itemDespensaService.delete(item.id!, { skipHandleError: true }).subscribe({
        next: () => {
          this.pendingItemId.set(null);
          this.list.get();
        },
        error: error => {
          this.pendingItemId.set(null);
          this.actionError.set(this.serverError(error));
        },
      });
    });
  }

  readonly asCalendarDate = asCalendarDate;

  private serverError(_error: unknown): string {
    return '::Pantry:ActionError';
  }
}
