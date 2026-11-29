# Debre Berhan Bus Service 

## Introduction

The Debre Berhan Bus Service Mobile Application is part of the Online Bus Ticket Booking System. Its passenger-related scope covers user information, trip schedules, seat reservations, bookings, tickets, payments, notifications, and feedback.

## User Information

The users table stores user information, including full name, email, password hash, profile image, gender, account status, and creation date.

## Bus and Trip Information

The buses table contains bus details such as plate number, bus name, model, manufacturer, manufacturing year, capacity, bus type, and status.

The bus_seats table stores seat numbers, seat types, and active status.

The routes table contains route names, origins, destinations, distances, base prices, and estimated durations.

The trips table stores route, bus, and driver references, departure time, expected arrival time, actual departure time, actual arrival time, and ticket price.

## Booking and Seat Reservation

The bookings table stores booking references, passenger IDs, trip IDs, booking dates, number of seats, total amounts, and booking statuses.

The booking_seats table records the seats associated with each booking and their respective prices.

Seat reservation takes place immediately, and the system prevents double booking of the same seat for a particular trip.

## Tickets

The tickets table stores booking IDs, ticket numbers, QR code tokens, issue dates, and ticket statuses.

Each booking is associated with one ticket.

## Payments

The payments table stores booking IDs, transaction references, payment methods, amounts, payment statuses, and payment dates.

The system supports online payments only. Booking confirmation takes place after successful payment.

## Notifications and Feedback

The notifications table stores user IDs, notification titles, messages, notification types, read status, and creation dates.

The feedback table stores user IDs, ratings, comments, and creation dates. One feedback entry per user per trip is an optional constraint.

## Booking Rules

Booking cancellation is handled by passengers and supervisors. Every route starts from Debre Berhan, and each booking has one associated ticket.



**Debre Berhan Bus Service**
