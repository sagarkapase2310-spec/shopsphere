import apiClient from './apiClient';
import type { Address, AddressRequest } from '../types/order';

export async function getMyAddresses(): Promise<Address[]> {
  const response = await apiClient.get<Address[]>('/api/addresses');
  return response.data;
}

export async function addAddress(request: AddressRequest): Promise<Address> {
  const response = await apiClient.post<Address>('/api/addresses', request);
  return response.data;
}

export async function deleteAddress(id: number): Promise<void> {
  await apiClient.delete(`/api/addresses/${id}`);
}
