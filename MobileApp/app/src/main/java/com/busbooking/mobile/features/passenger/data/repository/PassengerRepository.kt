package com.busbooking.mobile.features.passenger.data.repository

import com.busbooking.mobile.core.network.ApiClient
import com.busbooking.mobile.core.network.NetworkResult
import com.busbooking.mobile.features.passenger.data.remote.PassengerApiService

interface PassengerRepository {
    suspend fun getMyBookings(): NetworkResult<List<Any>>
}

class PassengerRepositoryImpl(
    private val apiService: PassengerApiService = ApiClient.createService()
) : PassengerRepository {

    override suspend fun getMyBookings(): NetworkResult<List<Any>> {
        return try {
            val response = apiService.getMyBookings()
            if (response.isSuccessful && response.body() != null) {
                NetworkResult.Success(response.body()!!)
            } else {
                NetworkResult.Error("Failed to fetch bookings: ${response.code()}", response.code())
            }
        } catch (e: Exception) {
            NetworkResult.Error(e.localizedMessage ?: "Network error while loading bookings")
        }
    }
}
