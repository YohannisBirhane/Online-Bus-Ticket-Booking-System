package com.busbooking.mobile.features.driver.data.remote

import retrofit2.Response
import retrofit2.http.GET
import retrofit2.http.POST
import retrofit2.http.Path
import retrofit2.http.Query

/**
 * Driver API endpoints contract.
 * Prepared for assigned schedules, manifest review, QR scanning verification, and trip status updates.
 */
interface DriverApiService {

    @GET("driver/assigned-trips")
    suspend fun getAssignedTrips(): Response<List<Any>>

    @GET("driver/trips/{tripId}/passengers")
    suspend fun getPassengerManifest(@Path("tripId") tripId: String): Response<List<Any>>

    @POST("driver/tickets/verify")
    suspend fun verifyTicketQr(@Query("qrCode") qrCode: String): Response<Any>

    @POST("driver/trips/{tripId}/status")
    suspend fun updateTripStatus(
        @Path("tripId") tripId: String,
        @Query("status") status: String
    ): Response<Unit>
}
