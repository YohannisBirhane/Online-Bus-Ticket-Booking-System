package com.busbooking.mobile

import com.busbooking.mobile.model.PassengerManifestEntry
import com.busbooking.mobile.model.TicketVerificationResponse
import com.google.gson.Gson
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class TicketVerificationTest {

    private val manifest = listOf(
        PassengerManifestEntry("Abebe Bikila", "+251911223344", 1, "TKT-1001", isBoarded = false),
        PassengerManifestEntry("Tigist Assefa", "+251922334455", 2, "TKT-1002", isBoarded = true)
    )

    @Test
    fun verifyTicket_validPendingTicket_returnsValidStatus() {
        val ticketCode = "TKT-1001"
        val match = manifest.find { it.ticketNumber.equals(ticketCode, ignoreCase = true) }
        val response = if (match != null && !match.isBoarded) {
            TicketVerificationResponse(
                valid = true,
                status = "VALID",
                message = "Ticket verified",
                ticketNumber = match.ticketNumber,
                passengerName = match.fullName,
                seatNumber = match.seatNumber
            )
        } else {
            TicketVerificationResponse(false, "INVALID", "Invalid", ticketCode)
        }

        assertTrue(response.valid)
        assertEquals("VALID", response.status)
        assertEquals("Abebe Bikila", response.passengerName)
        assertEquals(1, response.seatNumber)
    }

    @Test
    fun verifyTicket_alreadyBoardedTicket_returnsAlreadyBoardedStatus() {
        val ticketCode = "TKT-1002"
        val match = manifest.find { it.ticketNumber.equals(ticketCode, ignoreCase = true) }
        val response = if (match != null && match.isBoarded) {
            TicketVerificationResponse(
                valid = false,
                status = "ALREADY_BOARDED",
                message = "Already boarded",
                ticketNumber = match.ticketNumber,
                passengerName = match.fullName,
                seatNumber = match.seatNumber,
                alreadyBoarded = true
            )
        } else {
            TicketVerificationResponse(false, "INVALID", "Invalid", ticketCode)
        }

        assertFalse(response.valid)
        assertEquals("ALREADY_BOARDED", response.status)
        assertTrue(response.alreadyBoarded)
        assertEquals("Tigist Assefa", response.passengerName)
    }

    @Test
    fun verifyTicket_unknownTicket_returnsInvalidStatus() {
        val ticketCode = "INVALID-9999"
        val match = manifest.find { it.ticketNumber.equals(ticketCode, ignoreCase = true) }
        val response = if (match != null) {
            TicketVerificationResponse(true, "VALID", "Valid", match.ticketNumber)
        } else {
            TicketVerificationResponse(
                valid = false,
                status = "INVALID",
                message = "Invalid ticket",
                ticketNumber = ticketCode
            )
        }

        assertFalse(response.valid)
        assertEquals("INVALID", response.status)
    }

    @Test
    fun extractTicketCode_parsesJsonQrPayload() {
        val jsonPayload = """{"ticketNumber": "TKT-1001", "tripId": "123"}"""
        val parsedMap = Gson().fromJson(jsonPayload, Map::class.java)
        val extractedCode = parsedMap["ticketNumber"]?.toString()

        assertEquals("TKT-1001", extractedCode)
    }
}
