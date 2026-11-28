package com.busbooking.mobile.features.passenger.data.remote

import retrofit2.Response
import retrofit2.http.GET
import retrofit2.http.POST
import retrofit2.http.Path
import retrofit2.http.Query

/**
 * Passenger API endpoints contract.
 * Note: Endpoints are prepared as clean interface definitions for the upcoming backend.
 */
interface PassengerApiService {

    @GET("trips/search")
    suspend fun searchTrips(
        @Query("origin") origin: String,
        @Query("destination") destination: String,
        @Query("date") date: String
    ): Response<List<Any>>

    @GET("trips/{id}/seats")
    suspend fun getSeatLayout(@Path("id") tripId: String): Response<Any>

    @GET("bookings/my-bookings")
    suspend fun getMyBookings(): Response<List<Any>>

    @POST("bookings/{id}/cancel")
    suspend fun cancelBooking(@Path("id") bookingId: String): Response<Unit>
}
