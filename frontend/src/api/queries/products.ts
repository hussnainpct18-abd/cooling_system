import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { toast } from 'sonner';
import { apiFetch } from '../client';
import { queryKeys } from '../queryKeys';
import type { Product, ProductRequest } from '../types';

/** GET /api/products: each product with the rooms that hold it now. */
export function useProducts(includeInactive = false) {
  return useQuery({
    queryKey: queryKeys.products(includeInactive),
    queryFn: ({ signal }) =>
      apiFetch<Product[]>(`/api/products${includeInactive ? '?includeInactive=true' : ''}`, { signal }),
    staleTime: 60_000,
  });
}

/** POST /api/products (id undefined) or PUT /api/products/{id}. Administrator only. */
export function useSaveProduct(id?: number) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: ProductRequest) =>
      id === undefined
        ? apiFetch<Product>('/api/products', { method: 'POST', body })
        : apiFetch<Product>(`/api/products/${id}`, { method: 'PUT', body }),
    onSuccess: (product) => {
      toast.success(id === undefined ? `${product.name} created` : `${product.name} saved`);
      void queryClient.invalidateQueries({ queryKey: queryKeys.productsAll });
      void queryClient.invalidateQueries({ queryKey: queryKeys.roomsAll }); // effective ranges may change
    },
  });
}

export function useDeactivateProduct() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (product: Product) => apiFetch<void>(`/api/products/${product.id}`, { method: 'DELETE' }),
    onSuccess: (_, product) => {
      toast.success(`${product.name} deactivated`);
      void queryClient.invalidateQueries({ queryKey: queryKeys.productsAll });
    },
  });
}
