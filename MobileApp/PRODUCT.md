# Product

<!-- impeccable:product-schema 1 -->

## Platform

android

## Users

- Passengers use an Android phone to find trips and reserve seats.
- Drivers use an Android phone to publish trips for their assigned bus and route, check seat availability, and view passenger manifests.
- An administrator account is required for development data; an administrator dashboard is not part of this release.

## Product Purpose

The mobile app connects passengers and drivers to the bus booking system. Success means role-authorized users can manage their account and complete their role's trip tasks through the app.

## Positioning

The Android app uses a separate .NET API on the development PC; that API is the only component that connects to SQL Server LocalDB.

## Operating Context

The current development workflow runs the API and LocalDB on the PC and connects a physical Android phone through Android Studio wireless debugging and ADB reverse port forwarding.

## Capabilities and Constraints

- Driver, Passenger, and Administrator roles are stored in the database.
- Each driver has one assigned bus and one assigned route. Drivers cannot change either assignment when creating a trip.
- All sample routes begin in Debre Berhan.
- A selected seat is held for five minutes while simulated payment is incomplete. Successful payment marks it sold; payment failure, cancellation, or expiry releases it.
- The initial mobile release includes driver and passenger sign-in and dashboards. Admin account creation is included, but admin mobile access and dashboard are deferred.
- Development sample records must be distinguishable from production data. No payment provider is integrated.

## Evidence on Hand

- The Android application and .NET API are in the repository.
- The development SQL Server LocalDB database contains `dbo.Roles` and `dbo.Users`; trip, fleet, and booking tables are not present in the inspected schema.

## Product Principles

- Enforce role and driver assignment rules on the API, not only in the user interface.
- Keep passenger seat availability consistent when two users try to reserve the same seat.
- Make the difference between an unpaid hold and a completed sale clear.
- Preserve passenger and driver data in the shared database through the API.
