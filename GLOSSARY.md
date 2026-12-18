# Reservr

The language of Reservr, a back-office tool used by the **Staff members** of a **Venue** on behalf of its **Customers**, starting with bowling.

## Language

### Place and people

**Venue**:
A place with **Lanes** whose **Staff members** use Reservr.
_Avoid_: Centre, sports centre, bowling centre, tenant

**Staff member**:
A person who works with Reservr. Staff members create **Reservations** and, by doing so, book **Lanes** for **Customers**.
_Avoid_: User, requester

**Customer**:
The person a **Reservation** is for. A customer asks for a reservation; a **Staff member** creates it.
_Avoid_: User

### Lanes

**Lane**:
A single bowling lane, known to **Staff members** and **Customers** by its **Lane number**.

**Lane number**:
The number of a **Lane** as shown to **Customers**. No two lanes of the same **Venue** have the same lane number.

**Lane outage**:
A **Time range** during which a **Lane** is out of service, typically for a repair; no **Lane booking** may **Overlap** it.
_Avoid_: Closure, blocking, downtime, maintenance window

**Opening hours**:
The part of each day during which the **Lanes** are open to **Customers**; for now 08:00–24:00 Europe/Prague every day.
_Avoid_: Working hours, business hours

### Reservations

**Reservation**:
One or more **Lane bookings** created together for one **Customer**, all with some **Shared time**.
_Avoid_: Booking

**Reservation contact details**:
The **Customer**'s name, with an optional phone and email, recorded on one **Reservation**.
_Avoid_: Contact, customer data, customer info

**Reservation note**:
A short free text that **Staff members** keep on one **Reservation**, typically about the visit; a reservation has at most one.
_Avoid_: Comment, remark, staff note

**Lane booking**:
One **Lane** booked for one **Time range** within a **Reservation**.
_Avoid_: Booking, block, part, lane (for the booking)

**Time range**:
The time from a start up to, but not including, an end.
_Avoid_: Range, block, time block, window

**Overlap**:
The relation between two **Time ranges** that have at least one instant in common. Time ranges that only touch do not overlap.

**Shared time**:
The time that lies within the **Time ranges** of all **Lane bookings** in a **Reservation**.
_Avoid_: Window, common window

**Conflict**:
Two **Lane bookings** on the same **Lane** whose **Time ranges** **Overlap**.
_Avoid_: Collision, double booking

**Cancellation**:
A **Staff member** ending a **Reservation** before it is played, typically because the **Customer** will not come. A cancelled reservation is kept, but its **Lane bookings** no longer occupy their **Lanes**.
_Avoid_: Deletion, storno, removal

**Day schedule**:
All **Lanes** of a **Venue** together with the **Reservations** and **Lane outages** that occupy them on one day.
_Avoid_: Agenda, overview, timetable, scheduler (the UI component that shows it)
