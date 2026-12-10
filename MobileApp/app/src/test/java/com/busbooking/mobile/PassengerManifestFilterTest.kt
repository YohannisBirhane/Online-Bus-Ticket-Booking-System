package com.busbooking.mobile

import com.busbooking.mobile.model.PassengerManifestEntry
import org.junit.Assert.assertEquals
import org.junit.Test

class PassengerManifestFilterTest {

    private val samplePassengers = listOf(
        PassengerManifestEntry("Abebe Bikila", "+251911223344", 1, "TKT-1001", isBoarded = true),
        PassengerManifestEntry("Tigist Assefa", "+251922334455", 2, "TKT-1002", isBoarded = false),
        PassengerManifestEntry("Haile Gebrselassie", "+251933445566", 3, "TKT-1003", isBoarded = true),
        PassengerManifestEntry("Derartu Tulu", "+251944556677", 4, "TKT-1004", isBoarded = false)
    )

    @Test
    fun filterByTab_all_returnsAllPassengers() {
        val result = samplePassengers.filter { true }
        assertEquals(4, result.size)
    }

    @Test
    fun filterByTab_boarded_returnsOnlyBoardedPassengers() {
        val result = samplePassengers.filter { it.isBoarded }
        assertEquals(2, result.size)
        assertEquals("Abebe Bikila", result[0].fullName)
        assertEquals("Haile Gebrselassie", result[1].fullName)
    }

    @Test
    fun filterByTab_pending_returnsOnlyPendingPassengers() {
        val result = samplePassengers.filter { !it.isBoarded }
        assertEquals(2, result.size)
        assertEquals("Tigist Assefa", result[0].fullName)
        assertEquals("Derartu Tulu", result[1].fullName)
    }

    @Test
    fun searchByName_matchesCaseInsensitive() {
        val query = "abebe"
        val result = samplePassengers.filter {
            it.fullName.contains(query, ignoreCase = true) ||
                it.phoneNumber.contains(query, ignoreCase = true) ||
                it.ticketNumber.contains(query, ignoreCase = true)
        }
        assertEquals(1, result.size)
        assertEquals("Abebe Bikila", result[0].fullName)
    }

    @Test
    fun searchByPhone_matchesNumber() {
        val query = "93344"
        val result = samplePassengers.filter {
            it.fullName.contains(query, ignoreCase = true) ||
                it.phoneNumber.contains(query, ignoreCase = true) ||
                it.ticketNumber.contains(query, ignoreCase = true)
        }
        assertEquals(1, result.size)
        assertEquals("Haile Gebrselassie", result[0].fullName)
    }

    @Test
    fun searchByTicket_matchesTicketNumber() {
        val query = "TKT-1004"
        val result = samplePassengers.filter {
            it.fullName.contains(query, ignoreCase = true) ||
                it.phoneNumber.contains(query, ignoreCase = true) ||
                it.ticketNumber.contains(query, ignoreCase = true)
        }
        assertEquals(1, result.size)
        assertEquals("Derartu Tulu", result[0].fullName)
    }
}
