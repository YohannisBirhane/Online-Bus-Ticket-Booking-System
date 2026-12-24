package com.busbooking.mobile

import com.busbooking.mobile.model.DriverTrip
import com.busbooking.mobile.model.PassengerTrip
import com.busbooking.mobile.model.UpdateTripStatusRequest
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class TripStatusTest {

    @Test
    fun updateTripStatusRequest_createsCorrectPayloadWithoutReason() {
        val request = UpdateTripStatusRequest(status = "Boarding")
        assertEquals("Boarding", request.status)
        assertNull(request.delayReason)
    }

    @Test
    fun updateTripStatusRequest_createsCorrectPayloadWithDelayReason() {
        val request = UpdateTripStatusRequest(
            status = "Delayed",
            delayReason = "Road construction on main highway"
        )
        assertEquals("Delayed", request.status)
        assertEquals("Road construction on main highway", request.delayReason)
    }

    @Test
    fun driverTrip_updatesStatusCorrectly() {
        val initialTrip = DriverTrip(
            tripId = "101",
            origin = "Addis Ababa",
            destination = "Debre Berhan",
            busName = "Express 1",
            busLevel = "Level 1",
            seatCapacity = 45,
            departureTime = "2026-03-30T08:00:00Z",
            fare = 250.0,
            status = "Scheduled",
            seatsAvailable = 45,
            passengers = emptyList()
        )

        val boardingTrip = initialTrip.copy(status = "Boarding")
        assertEquals("Boarding", boardingTrip.status)

        val delayedTrip = boardingTrip.copy(
            status = "Delayed",
            delayReason = "Mechanical inspection"
        )
        assertEquals("Delayed", delayedTrip.status)
        assertEquals("Mechanical inspection", delayedTrip.delayReason)

        val completedTrip = delayedTrip.copy(status = "Completed")
        assertEquals("Completed", completedTrip.status)
    }

    @Test
    fun passengerTrip_reflectsUpdatedStatusAndDelayReason() {
        val passengerTrip = PassengerTrip(
            tripId = "101",
            origin = "Addis Ababa",
            destination = "Debre Berhan",
            busName = "Express 1",
            busLevel = "Level 1",
            seatCapacity = 45,
            departureTime = "2026-03-30T08:00:00Z",
            fare = 250.0,
            seatsAvailable = 45,
            occupiedSeats = emptyList(),
            driverName = "Tadesse",
            driverPhone = "+251911000000",
            status = "Delayed",
            delayReason = "Rain & poor visibility"
        )

        assertEquals("Delayed", passengerTrip.status)
        assertEquals("Rain & poor visibility", passengerTrip.delayReason)
    }
}
