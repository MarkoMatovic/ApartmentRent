import apiClient from './client';
import { ApartmentDto, GetApartmentDto, ApartmentFilters, ApartmentInputDto, ApartmentUpdateInputDto, UploadedImage } from '../types/apartment';

export interface PagedResponse<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

// The backend serializes enums as string names (JsonStringEnumConverter) —
// normalize them back to the backend's numeric values on every read.
const LISTING_TYPE_VALUES: Record<string, number> = { Rent: 1, Sale: 2 };
// Mirrors ApartmentType in LandlordApp/src/Modules/Listings/Models/ApartmentType.cs
const APARTMENT_TYPE_VALUES: Record<string, number> = {
  Studio: 0, OneRoom: 1, TwoRoom: 2, ThreeRoom: 3, FourRoom: 4, House: 5,
};

const normalizeApartment = <T extends { listingType?: any; apartmentType?: any }>(a: T): T => ({
  ...a,
  listingType: typeof a.listingType === 'string'
    ? (LISTING_TYPE_VALUES[a.listingType] ?? a.listingType)
    : a.listingType,
  apartmentType: typeof a.apartmentType === 'string'
    ? (APARTMENT_TYPE_VALUES[a.apartmentType] ?? a.apartmentType)
    : a.apartmentType,
});

export interface RoommateWantedResult {
  isLookingForRoommate: boolean;
  soughtByUserId: number | null;
  /** False while the listing is not published: nobody sees the notice then. */
  listingIsActive: boolean;
}

export interface SemanticSearchStatus {
  /** False while the server's model is not ready; the search box is hidden then. */
  available: boolean;
}

export const apartmentsApi = {
  getSemanticSearchStatus: async (): Promise<SemanticSearchStatus> =>
    (await apiClient.get<SemanticSearchStatus>('/api/v1/rent/semantic-search/status')).data,

  /** Published listings closest in meaning to the description, best first. */
  semanticSearch: async (query: string, filters: { city?: string; maxRent?: number } = {}): Promise<ApartmentDto[]> => {
    const params: Record<string, string | number> = { query };
    if (filters.city?.trim()) params.city = filters.city.trim();
    if (filters.maxRent) params.maxRent = filters.maxRent;
    return (await apiClient.get<ApartmentDto[]>('/api/v1/rent/semantic-search', { params })).data;
  },

  getAll: async (filters?: ApartmentFilters): Promise<PagedResponse<ApartmentDto>> => {
    const params: Record<string, any> = {};

    if (filters) {
      if (filters.listingType !== undefined) params.listingType = filters.listingType;
      if (filters.city?.trim()) params.city = filters.city.trim();
      if (filters.minRent) params.minRent = Number(filters.minRent);
      if (filters.maxRent) params.maxRent = Number(filters.maxRent);
      if (filters.numberOfRooms) params.numberOfRooms = Number(filters.numberOfRooms);
      if (filters.apartmentType !== undefined) params.apartmentType = filters.apartmentType;
      if (filters.isFurnished !== undefined) params.isFurnished = filters.isFurnished;
      if (filters.hasParking !== undefined) params.hasParking = filters.hasParking;
      if (filters.hasBalcony !== undefined) params.hasBalcony = filters.hasBalcony;
      if (filters.isPetFriendly !== undefined) params.isPetFriendly = filters.isPetFriendly;
      if (filters.isSmokingAllowed !== undefined) params.isSmokingAllowed = filters.isSmokingAllowed;
      if (filters.isImmediatelyAvailable !== undefined) params.isImmediatelyAvailable = filters.isImmediatelyAvailable;
      if (filters.isLookingForRoommate) params.isLookingForRoommate = true;
      if (filters.availableFrom) params.availableFrom = filters.availableFrom;
      if (filters.page) params.page = filters.page;
      if (filters.pageSize) params.pageSize = filters.pageSize;
    }

    const response = await apiClient.get<PagedResponse<ApartmentDto>>(`/api/v1/rent/get-all-apartments`, {
      params,
    });

    return { ...response.data, items: (response.data.items ?? []).map(normalizeApartment) };
  },

  getById: async (id: number): Promise<GetApartmentDto> => {
    const response = await apiClient.get<GetApartmentDto>(`/api/v1/rent/get-apartment`, {
      params: { id },
    });
    return normalizeApartment(response.data);
  },

  getMyApartments: async (): Promise<ApartmentDto[]> => {
    const response = await apiClient.get<any>(`/api/v1/rent/get-my-apartments`);
    let apartments = response.data?.items || response.data?.Items || response.data;
    if (!Array.isArray(apartments)) {
      apartments = [];
    }
    return apartments.map(normalizeApartment);
  },

  create: async (data: ApartmentInputDto): Promise<GetApartmentDto> => {
    const response = await apiClient.post<GetApartmentDto>(`/api/v1/rent/create-apartment`, data);
    return normalizeApartment(response.data);
  },

  update: async (id: number, data: ApartmentUpdateInputDto): Promise<ApartmentDto> => {
    const response = await apiClient.put<ApartmentDto>(`/api/v1/rent/update-apartment/${id}`, data);
    return normalizeApartment(response.data);
  },

  /** The landlord, or a tenant who lives there, puts up or takes down the "roommate wanted" notice. */
  getRoommateWanted: async (id: number): Promise<RoommateWantedResult> => {
    const response = await apiClient.get<RoommateWantedResult>(`/api/v1/rent/${id}/roommate-wanted`);
    return response.data;
  },

  setRoommateWanted: async (id: number, isLookingForRoommate: boolean): Promise<RoommateWantedResult> => {
    const response = await apiClient.put<RoommateWantedResult>(`/api/v1/rent/${id}/roommate-wanted`, { isLookingForRoommate });
    return response.data;
  },

  delete: async (id: number): Promise<void> => {
    await apiClient.delete(`/api/v1/rent/delete-apartment/${id}`);
  },

  activate: async (id: number): Promise<void> => {
    await apiClient.put(`/api/v1/rent/activate-apartment/${id}`);
  },

  uploadImages: async (files: File[]): Promise<UploadedImage[]> => {
    const formData = new FormData();
    files.forEach((file) => {
      formData.append('files', file);
    });

    const response = await apiClient.post<UploadedImage[]>(`/api/v1/rent/upload-images`, formData, {
      headers: {
        'Content-Type': 'multipart/form-data',
      },
    });
    return response.data;
  },
};

