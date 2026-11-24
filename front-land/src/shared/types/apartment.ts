export enum ApartmentType {
  Studio = 0,
  OneRoom = 1,
  TwoRoom = 2,
  ThreeRoom = 3,
  FourRoom = 4,
  House = 5,
}

export enum ListingType {
  Rent = 1,  // Izdavanje
  Sale = 2   // Prodaja
}

export interface Apartment {
  apartmentId: number;
  landlordId?: number;
  title: string;
  description?: string;
  rent: number;
  address: string;
  city?: string;
  postalCode?: string;
  availableFrom?: string;
  availableUntil?: string;
  numberOfRooms?: number;
  rentIncludeUtilities?: boolean;
  latitude?: number;
  longitude?: number;
  sizeSquareMeters?: number;
  apartmentType: ApartmentType;
  listingType: ListingType;
  isFurnished: boolean;
  hasBalcony: boolean;
  hasElevator: boolean;
  hasParking: boolean;
  hasInternet: boolean;
  hasAirCondition: boolean;
  isPetFriendly: boolean;
  isSmokingAllowed: boolean;
  depositAmount?: number;
  minimumStayMonths?: number;
  maximumStayMonths?: number;
  isImmediatelyAvailable: boolean;
  apartmentImages?: ApartmentImage[];
  isActive?: boolean;
}

export interface ApartmentImage {
  imageId: number;
  apartmentId: number;
  imageUrl: string;
  thumbnailUrl?: string | null;
  isPrimary: boolean;
}

export interface UploadedImage {
  url: string;
  thumbnailUrl: string | null;
}

export interface ApartmentDto {
  apartmentId: number;
  title: string;
  rent: number;
  price?: number;
  address: string;
  city: string;
  latitude?: number;
  longitude?: number;
  sizeSquareMeters?: number;
  apartmentType?: ApartmentType;
  listingType?: ListingType;
  isFurnished?: boolean;
  isImmediatelyAvailable?: boolean;
  isActive?: boolean;
  apartmentImages?: ApartmentImage[];
  isLookingForRoommate?: boolean;
  /** A tenant who lives there is looking for a roommate; the apartment itself is not for rent. */
  roommateSoughtByTenant?: boolean;
  averageRating?: number;
  reviewCount?: number;
  isFeatured?: boolean;
  featuredUntil?: string;
}

export interface GetApartmentDto {
  apartmentId: number;
  title: string;
  description: string;
  rent: number;
  price?: number;
  address: string;
  city: string;
  postalCode: string;
  availableFrom: string;
  availableUntil: string;
  numberOfRooms: number;
  rentIncludeUtilities: boolean;
  latitude?: number;
  longitude?: number;
  sizeSquareMeters?: number;
  apartmentType: ApartmentType;
  listingType: ListingType;
  isFurnished: boolean;
  hasBalcony: boolean;
  hasElevator: boolean;
  hasParking: boolean;
  hasInternet: boolean;
  hasAirCondition: boolean;
  isPetFriendly: boolean;
  isSmokingAllowed: boolean;
  depositAmount?: number;
  minimumStayMonths?: number;
  maximumStayMonths?: number;
  isImmediatelyAvailable: boolean;
  apartmentImages?: ApartmentImage[];
  isLookingForRoommate?: boolean;
  /** Who to write to about the room: the landlord, or the tenant who is looking. */
  roommateSoughtByUserId?: number | null;
  roommateSoughtByName?: string | null;
  /** A tenant who lives there is looking, not the landlord. */
  roommateSoughtByTenant?: boolean;
  roommateSoughtUntil?: string | null;
  contactPhone?: string;
  landlordId?: number;
  landlordName?: string;
  landlordEmail?: string;
  averageRating?: number;
  reviewCount?: number;
  isFeatured?: boolean;
  featuredUntil?: string;
}

export interface ApartmentFilters {
  listingType?: ListingType;
  city?: string;
  minRent?: number;
  maxRent?: number;
  numberOfRooms?: number;
  apartmentType?: ApartmentType;
  isFurnished?: boolean;
  hasParking?: boolean;
  hasBalcony?: boolean;
  isPetFriendly?: boolean;
  isSmokingAllowed?: boolean;
  isImmediatelyAvailable?: boolean;
  /** Only listings where a roommate is wanted. */
  isLookingForRoommate?: boolean;
  availableFrom?: string;
  page?: number;
  pageSize?: number;
}

export interface ApartmentSearchParams {
  location?: string;
  moveIn?: string;
  moveOut?: string;
  [key: string]: string | undefined;
}

export interface ApartmentInputDto {
  title: string;
  description?: string;
  rent: number;
  price?: number;
  address: string;
  city?: string;
  postalCode?: string;
  availableFrom?: string;
  availableUntil?: string;
  numberOfRooms?: number;
  rentIncludeUtilities?: boolean;
  latitude?: number;
  longitude?: number;
  sizeSquareMeters?: number;
  apartmentType: ApartmentType;
  listingType?: ListingType;
  isFurnished: boolean;
  hasBalcony: boolean;
  hasElevator: boolean;
  hasParking: boolean;
  hasInternet: boolean;
  hasAirCondition: boolean;
  isPetFriendly: boolean;
  isSmokingAllowed: boolean;
  depositAmount?: number;
  minimumStayMonths?: number;
  maximumStayMonths?: number;
  isImmediatelyAvailable: boolean;
  isLookingForRoommate?: boolean;
  contactPhone?: string;
  imageUrls?: string[];
}

export interface ApartmentUpdateInputDto {
  title?: string;
  description?: string;
  rent?: number;
  price?: number;
  address?: string;
  city?: string;
  postalCode?: string;
  availableFrom?: string;
  availableUntil?: string;
  numberOfRooms?: number;
  rentIncludeUtilities?: boolean;
  latitude?: number;
  longitude?: number;
  sizeSquareMeters?: number;
  apartmentType?: ApartmentType;
  listingType?: ListingType;
  isFurnished?: boolean;
  hasBalcony?: boolean;
  hasElevator?: boolean;
  hasParking?: boolean;
  hasInternet?: boolean;
  hasAirCondition?: boolean;
  isPetFriendly?: boolean;
  isSmokingAllowed?: boolean;
  depositAmount?: number;
  minimumStayMonths?: number;
  maximumStayMonths?: number;
  isImmediatelyAvailable?: boolean;
  isLookingForRoommate?: boolean;
  contactPhone?: string;
  imageUrls?: string[];
}
