package com.busbooking.mobile.features.driver.data.repository

import com.busbooking.mobile.core.network.ApiClient
import com.busbooking.mobile.core.network.NetworkResult
import com.busbooking.mobile.features.driver.data.remote.DriverApiService

interface DriverRepository {
    suspend fun getAssignedTrips(): NetworkResult<List<Any>>
}

class DriverRepositoryImpl(
    private val apiService: DriverApiService = ApiClient.createService()
) : DriverRepository {

    override suspend fun getAssignedTrips(): NetworkResult<List<Any>> {
        return try {
            val response = apiService.getAssignedTrips()
            if (response.isSuccessful && response.body() != null) {
                NetworkResult.Success(response.body()!!)
            } else {
                NetworkResult.Error("Failed to fetch assigned trips: ${response.code()}", response.code())
            }
        } catch (e: Exception) {
            NetworkResult.Error(e.localizedMessage ?: "Network error loading driver trips")
        }
    }
}
