import { apiClient } from './client';

// Price Prediction Types
export interface PricePredictionRequest {
    city: string;
    numberOfRooms: number;
    sizeSquareMeters: number;
    apartmentType: number;
    isFurnished: boolean;
    hasBalcony: boolean;
    hasParking: boolean;
    hasElevator: boolean;
}

// The response and metrics match the API; one definition, shared with the analytics API.
export type { PricePredictionResponse, ModelMetrics } from '../types/analytics';
import type { PricePredictionResponse, ModelMetrics } from '../types/analytics';

// Roommate Matching Types (one definition, shared with the analytics API)
export type { RoommateMatchScore } from '../types/analytics';
import type { RoommateMatchScore } from '../types/analytics';

export const machineLearningApi = {
    // Price Prediction
    predictPrice: async (request: PricePredictionRequest): Promise<PricePredictionResponse> => {
        const response = await apiClient.post('/api/v1/ml/predict-price', request);
        return response.data;
    },

    // Train ML Model (Admin only)
    trainModel: async (): Promise<ModelMetrics> => {
        const response = await apiClient.post('/api/v1/ml/train-price-model');
        return response.data;
    },

    // Get Model Metrics (Admin only)
    getModelMetrics: async (): Promise<ModelMetrics> => {
        const response = await apiClient.get('/api/v1/ml/model-metrics');
        return response.data;
    },

    // Whether an estimate can be made yet: from the model, or from enough similar listings
    canPredict: async (): Promise<boolean> => {
        const response = await apiClient.get<{ isTrained: boolean; canPredict: boolean }>('/api/v1/ml/is-model-trained');
        return response.data.canPredict;
    },

    // Roommate Matching
    getRoommateMatches: async (userId: number, topN: number = 10): Promise<RoommateMatchScore[]> => {
        const response = await apiClient.get(`/api/v1/ml/roommate-matches?userId=${userId}&topN=${topN}`);
        return response.data;
    },

    // Calculate match score between two users
    calculateMatchScore: async (userId1: number, userId2: number): Promise<number> => {
        const response = await apiClient.get(`/api/v1/ml/match-score?userId1=${userId1}&userId2=${userId2}`);
        return response.data.matchScore;
    },
};
