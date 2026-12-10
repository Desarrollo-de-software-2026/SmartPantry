import type { AuditedEntityDto, PagedAndSortedResultRequestDto } from '@abp/ng.core';

export interface CreateProductoDto { nombre?: string; marca?: string | null; categoria?: string | null; urlImagen?: string | null; }
export interface ExternalProductDto {
  code?: string | null; name?: string | null; brand?: string | null; category?: string | null;
  quantity?: string | null; imageUrl?: string | null; isAlreadySaved?: boolean;
  ingredients?: string | null; ingredientsText?: string | null; allergens?: string[]; allergensText?: string | null;
  allergenTags?: string[]; matchedPreferences?: string[]; preferenceDataAvailable?: boolean;
  nutriScore?: string | null; novaGroup?: number | null; energyKcal100g?: number | null;
  fat100g?: number | null; sugars100g?: number | null; salt100g?: number | null;
}
export interface GetExternalProductInput { barcode: string; }
export interface GetProductosInput extends PagedAndSortedResultRequestDto { filter?: string; }
export interface ProductoDto extends AuditedEntityDto<string> {
  nombre?: string; marca?: string | null; categoria?: string | null; urlImagen?: string | null; codigoBarras?: string | null;
}
export interface SaveExternalProductResultDto {
  producto?: ProductoDto; yaExistia?: boolean; preferenceDataAvailable?: boolean; matchedPreferences?: string[];
}
export interface SearchExternalProductsInput { query: string; page?: number; pageSize?: number; }
export interface UpdateProductoDto { nombre?: string; marca?: string | null; categoria?: string | null; urlImagen?: string | null; }
