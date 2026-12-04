// @vitest-environment jsdom
import { getTestBed, TestBed } from '@angular/core/testing';
import { BrowserDynamicTestingModule, platformBrowserDynamicTesting } from '@angular/platform-browser-dynamic/testing';
import { ListService } from '@abp/ng.core';
import { Confirmation, ConfirmationService } from '@abp/ng.theme.shared';
import { FormBuilder } from '@angular/forms';
import { BehaviorSubject, Observable, of, Subject, throwError } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ItemDespensaDto, ItemDespensaService } from '../proxy/despensas';
import { ProductoService } from '../proxy/productos/producto.service';
import { Pantry } from './pantry';
import { asCalendarDate } from './pantry-date';

getTestBed().initTestEnvironment(BrowserDynamicTestingModule, platformBrowserDynamicTesting());

describe('Pantry component', () => {
  let component: Pantry;
  let listQuery: BehaviorSubject<{ skipCount: number; maxResultCount: number; sorting: string }>;
  let listService: { query$: Observable<unknown>; get: ReturnType<typeof vi.fn> };
  let service: {
    getList: ReturnType<typeof vi.fn>;
    create: ReturnType<typeof vi.fn>;
    update: ReturnType<typeof vi.fn>;
    markAsConsumed: ReturnType<typeof vi.fn>;
    delete: ReturnType<typeof vi.fn>;
  };
  let productoService: { getList: ReturnType<typeof vi.fn> };
  let confirmation: { warn: ReturnType<typeof vi.fn> };

  beforeEach(async () => {
    listQuery = new BehaviorSubject({ skipCount: 0, maxResultCount: 10, sorting: '' });
    listService = { query$: listQuery.asObservable(), get: vi.fn() };
    service = {
      getList: vi.fn(() => new Subject()),
      create: vi.fn(() => of({})),
      update: vi.fn(() => of({})),
      markAsConsumed: vi.fn(() => of(void 0)),
      delete: vi.fn(() => of(void 0)),
    };
    productoService = {
      getList: vi.fn(() => of({ items: [], totalCount: 0 })),
    };
    confirmation = { warn: vi.fn(() => of(Confirmation.Status.dismiss)) };

    TestBed.configureTestingModule({
      providers: [
        { provide: ListService, useValue: listService },
        { provide: ItemDespensaService, useValue: service },
        { provide: ProductoService, useValue: productoService },
        { provide: ConfirmationService, useValue: confirmation },
        FormBuilder,
      ],
    });
    component = TestBed.runInInjectionContext(() => new Pantry());
  });

  afterEach(() => TestBed.resetTestingModule());

  it('exposes loading while the list request is pending', () => {
    const response = new Subject<any>();
    service.getList.mockReturnValue(response);

    expect(component.itemsResource.isLoading()).toBe(true);
    expect(component.itemsResource.value().items).toEqual([]);
  });

  it('exposes the error state when the list request fails', async () => {
    service.getList.mockReturnValue(throwError(() => new Error('server detail')));

    await vi.waitFor(() => expect(component.itemsResource.error()).toBeTruthy());

    expect(component.itemsResource.error()).toBeTruthy();
  });

  it('exposes the empty state when the user has no items', async () => {
    service.getList.mockReturnValue(of({ items: [], totalCount: 0 }));

    await vi.waitFor(() => expect(component.itemsResource.isLoading()).toBe(false));

    expect(component.itemsResource.value().items).toEqual([]);
  });

  it('exposes results returned by the proxy', async () => {
    service.getList.mockReturnValue(of({
      items: [{ id: 'item-1', nombreProducto: 'Arroz' }],
      totalCount: 1,
    }));

    await vi.waitFor(() =>
      expect(component.itemsResource.value().items?.length).toBe(1),
    );

    expect(component.itemsResource.value().items?.[0]?.nombreProducto).toBe('Arroz');
  });

  it('adds a saved product to the pantry and refreshes the list', () => {
    const formValues = {
      idProducto: 'product-1',
      cantidad: 2,
      unidad: 'kg',
      fechaVencimiento: '2027-03-14',
      nota: 'Para una receta',
    };

    component.addForm.setValue(formValues);
    component.saveNewItem();

    expect(service.create).toHaveBeenCalledWith({
      idProducto: 'product-1',
      cantidad: 2,
      unidad: 'kg',
      fechaVencimiento: '2027-03-14',
      nota: 'Para una receta',
    }, { skipHandleError: true });

    expect(component.addOpen()).toBe(false);
    expect(component.adding()).toBe(false);
    expect(listService.get).toHaveBeenCalledOnce();
  });

  it('keeps the add form open with its values when the server rejects the item', () => {
    service.create.mockReturnValue(
      throwError(() => new Error('server error')),
    );

    const formValues = {
      idProducto: 'product-1',
      cantidad: 2,
      unidad: 'kg',
      fechaVencimiento: '2027-03-14',
      nota: 'Para una receta',
    };

    component.addOpen.set(true);
    component.addForm.setValue(formValues);
    component.saveNewItem();

    expect(component.addOpen()).toBe(true);
    expect(component.adding()).toBe(false);
    expect(component.addForm.getRawValue()).toEqual(formValues);
    expect(component.addError()).toBe('::Pantry:ActionError');
  });

  it('does not send the add request when quantity is negative', () => {
    component.addForm.setValue({
      idProducto: 'product-1',
      cantidad: -2,
      unidad: 'kg',
      fechaVencimiento: '',
      nota: '',
    });

    component.saveNewItem();

    expect(service.create).not.toHaveBeenCalled();
  });

  it('does not call update when the edit form contains invalid values', () => {
    component.editingItem.set({ id: 'item-1' } as ItemDespensaDto);
    component.editForm.setValue({ cantidad: -2, unidad: 'kg', fechaVencimiento: '', nota: ''});

    component.saveEdit();

    expect(service.update).not.toHaveBeenCalled();
  });

  it('updates an item with valid form values and refreshes the list', () => {
    component.editingItem.set({ id: 'item-1' } as ItemDespensaDto);
    component.editForm.setValue({
      cantidad: 2,
      unidad: 'kg',
      fechaVencimiento: '2026-12-15',
      nota: 'Prueba de edición',
    });

    component.saveEdit();

    expect(service.update).toHaveBeenCalledWith('item-1', {
      cantidad: 2,
      unidad: 'kg',
      fechaVencimiento: '2026-12-15',
      nota: 'Prueba de edición',
    }, { skipHandleError: true });
    expect(component.editOpen()).toBe(false);
    expect(component.saving()).toBe(false);
    expect(listService.get).toHaveBeenCalledOnce();
  });

  it('marks an unconsumed item as consumed and refreshes the list', () => {
    component.markConsumed({ id: 'item-1', estaConsumido: false } as ItemDespensaDto);

    expect(service.markAsConsumed).toHaveBeenCalledWith('item-1', { skipHandleError: true });
    expect(component.pendingItemId()).toBeNull();
    expect(listService.get).toHaveBeenCalledOnce();
  });

  it('does not send a consume request for an already consumed item', () => {
    component.markConsumed({ id: 'item-1', estaConsumido: true } as ItemDespensaDto);

    expect(service.markAsConsumed).not.toHaveBeenCalled();
    expect(listService.get).not.toHaveBeenCalled();
  });

  it('does not call delete when the confirmation is canceled', () => {
    confirmation.warn.mockReturnValue(of(Confirmation.Status.dismiss));

    component.confirmDelete({ id: 'item-1' } as ItemDespensaDto);

    expect(confirmation.warn).toHaveBeenCalledOnce();
    expect(service.delete).not.toHaveBeenCalled();
  });

  it('calls delete only after the confirmation is accepted', () => {
    confirmation.warn.mockReturnValue(of(Confirmation.Status.confirm));

    component.confirmDelete({ id: 'item-1' } as ItemDespensaDto);

    expect(service.delete).toHaveBeenCalledWith('item-1', { skipHandleError: true });
  });

  // ---------- Reintentar ----------

  it('retry asks the list service to reload', () => {
    component.retry();

    expect(listService.get).toHaveBeenCalledOnce();
  });

  // ---------- Validación ----------

  it('does not send the add request when no product is selected', () => {
    component.addForm.setValue({
      idProducto: '',
      cantidad: null,
      unidad: '',
      fechaVencimiento: '',
      nota: '',
    });

    component.saveNewItem();

    expect(component.addForm.controls.idProducto.hasError('required')).toBe(true);
    expect(service.create).not.toHaveBeenCalled();
  });

  it('does not send the add request when there is a quantity without a unit', () => {
    component.addForm.setValue({
      idProducto: 'product-1',
      cantidad: 2,
      unidad: '',
      fechaVencimiento: '',
      nota: '',
    });

    component.saveNewItem();

    expect(component.addForm.hasError('quantityUnitPair')).toBe(true);
    expect(service.create).not.toHaveBeenCalled();
  });

  it('does not send the add request when there is a unit without a quantity', () => {
    component.addForm.setValue({
      idProducto: 'product-1',
      cantidad: null,
      unidad: 'kg',
      fechaVencimiento: '',
      nota: '',
    });

    component.saveNewItem();

    expect(component.addForm.hasError('quantityUnitPair')).toBe(true);
    expect(service.create).not.toHaveBeenCalled();
  });

  it('does not send the add request when the expiry date does not exist', () => {
    component.addForm.setValue({
      idProducto: 'product-1',
      cantidad: null,
      unidad: '',
      fechaVencimiento: '2026-02-31',
      nota: '',
    });

    component.saveNewItem();

    expect(component.addForm.controls.fechaVencimiento.hasError('invalidDate')).toBe(true);
    expect(service.create).not.toHaveBeenCalled();
  });

  it('does not call update when the edit form has a quantity without a unit', () => {
    component.editingItem.set({ id: 'item-1' } as ItemDespensaDto);
    component.editForm.setValue({ cantidad: 2, unidad: '', fechaVencimiento: '', nota: '' });

    component.saveEdit();

    expect(component.editForm.hasError('quantityUnitPair')).toBe(true);
    expect(service.update).not.toHaveBeenCalled();
  });

  it('sends null optional fields when only the product is chosen', () => {
    component.addForm.setValue({
      idProducto: 'product-1',
      cantidad: null,
      unidad: '',
      fechaVencimiento: '',
      nota: '',
    });

    component.saveNewItem();

    expect(service.create).toHaveBeenCalledWith({
      idProducto: 'product-1',
      cantidad: null,
      unidad: null,
      fechaVencimiento: null,
      nota: null,
    }, { skipHandleError: true });
  });

  // ---------- Cancelación sin llamada al servidor ----------

  it('closing the add form does not call the server', () => {
    component.addOpen.set(true);

    component.closeAdd();

    expect(component.addOpen()).toBe(false);
    expect(service.create).not.toHaveBeenCalled();
  });

  it('closing the edit form does not call the server', () => {
    component.editingItem.set({ id: 'item-1' } as ItemDespensaDto);
    component.editOpen.set(true);

    component.closeEdit();

    expect(component.editOpen()).toBe(false);
    expect(service.update).not.toHaveBeenCalled();
  });

  it('cannot close the add form while a save is in progress', () => {
    component.addOpen.set(true);
    component.adding.set(true);

    component.closeAdd();

    expect(component.addOpen()).toBe(true);
  });

  it('does not send a second add request while one is in progress', () => {
    component.addForm.setValue({
      idProducto: 'product-1',
      cantidad: null,
      unidad: '',
      fechaVencimiento: '',
      nota: '',
    });
    component.adding.set(true);

    component.saveNewItem();

    expect(service.create).not.toHaveBeenCalled();
  });

  it('ignores a consume request while another action is pending', () => {
    component.pendingItemId.set('item-2');

    component.markConsumed({ id: 'item-1', estaConsumido: false } as ItemDespensaDto);

    expect(service.markAsConsumed).not.toHaveBeenCalled();
  });

  // ---------- Productos guardados ----------

  it('loads the saved products when the add form opens', () => {
    productoService.getList.mockReturnValue(
      of({ items: [{ id: 'product-1', nombre: 'Arroz' }], totalCount: 1 }),
    );

    component.openAdd();

    expect(productoService.getList).toHaveBeenCalledWith(
      { skipCount: 0, maxResultCount: 100, sorting: 'nombre' },
      { skipHandleError: true },
    );
    expect(component.addOpen()).toBe(true);
    expect(component.savedProducts().length).toBe(1);
    expect(component.loadingSavedProducts()).toBe(false);
  });

  it('shows an error when the saved products cannot be loaded', () => {
    productoService.getList.mockReturnValue(throwError(() => new Error('server detail')));

    component.openAdd();

    expect(component.addError()).toBe('::Pantry:ActionError');
    expect(component.loadingSavedProducts()).toBe(false);
  });

  // ---------- Errores del servidor ----------

  it('keeps the edit form open and shows an error when the update fails', () => {
    service.update.mockReturnValue(throwError(() => new Error('server detail')));
    component.editingItem.set({ id: 'item-1' } as ItemDespensaDto);
    component.editOpen.set(true);
    component.editForm.setValue({ cantidad: 2, unidad: 'kg', fechaVencimiento: '', nota: '' });

    component.saveEdit();

    expect(component.editOpen()).toBe(true);
    expect(component.saving()).toBe(false);
    expect(component.editError()).toBe('::Pantry:ActionError');
    expect(listService.get).not.toHaveBeenCalled();
  });

  it('shows an error and does not reload when marking as consumed fails', () => {
    service.markAsConsumed.mockReturnValue(throwError(() => new Error('server detail')));

    component.markConsumed({ id: 'item-1', estaConsumido: false } as ItemDespensaDto);

    expect(component.actionError()).toBe('::Pantry:ActionError');
    expect(component.pendingItemId()).toBeNull();
    expect(listService.get).not.toHaveBeenCalled();
  });

  it('refreshes the list after a confirmed delete succeeds', () => {
    confirmation.warn.mockReturnValue(of(Confirmation.Status.confirm));

    component.confirmDelete({ id: 'item-1' } as ItemDespensaDto);

    expect(component.pendingItemId()).toBeNull();
    expect(listService.get).toHaveBeenCalledOnce();
  });

  it('shows an error when a confirmed delete fails', () => {
    confirmation.warn.mockReturnValue(of(Confirmation.Status.confirm));
    service.delete.mockReturnValue(throwError(() => new Error('server detail')));

    component.confirmDelete({ id: 'item-1' } as ItemDespensaDto);

    expect(component.actionError()).toBe('::Pantry:ActionError');
    expect(component.pendingItemId()).toBeNull();
    expect(listService.get).not.toHaveBeenCalled();
  });


});

describe('Pantry date display', () => {
  it('preserves the calendar day from an ISO date without timezone shifting', () => {
    const date = asCalendarDate('2026-11-04T00:00:00Z');

    expect(date).not.toBeNull();
    expect(date?.getFullYear()).toBe(2026);
    expect(date?.getMonth()).toBe(10);
    expect(date?.getDate()).toBe(4);
  });

  it('returns no date when the optional expiry is missing or invalid', () => {
    expect(asCalendarDate(null)).toBeNull();
    expect(asCalendarDate('not-a-date')).toBeNull();
  });
});
