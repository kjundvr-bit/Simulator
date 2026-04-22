# Data Simulator v1 Spec and Plan

## 1. Scope (Confirmed)

This simulator will generate synthetic navigation, motion, and sonar-related outputs for downstream software testing.

Primary v1 outputs:
- NMEA GGA for position
- NMEA HDT for heading
- TSS1 for motion
- S7K for sonar data

Transport support in v1:
- UDP
- TCP (server mode)
- Multicast UDP

General behavior:
- Multiple outputs active simultaneously
- Each output/device has separate settings
- Desktop UI with clean operator workflow
- Save/load profiles

## 2. Timing and Rates (Confirmed)

- Position output: 50 Hz
- Motion output: 50 Hz
- Sonar output: 12 Hz initially

Design note:
- Internally run a simulation clock at 100 Hz to simplify deterministic interpolation and scheduling for 50 Hz and 12 Hz streams.

## 3. Navigation and Motion Model (Confirmed + Proposed)

Confirmed:
- Position progression is constant speed over great-circle path.

v1 simulation state:
- Latitude (deg)
- Longitude (deg)
- Ellipsoid height (m)
- Heading (deg true)
- Speed over ground (m/s or knots input, normalized internally)
- Pitch (deg)
- Roll (deg)
- Heave (m)

Proposed behavior knobs (per device profile):
- Height oscillation amplitude around base ellipsoid height
- Pitch/roll/heave generation mode (sine/noise/fixed)
- Frequency and phase controls for oscillatory motion

## 4. Message Requirements (Confirmed)

### 4.1 NMEA GGA (Position)
Must include:
- Time
- Latitude/longitude
- GPS quality fixed to `4` for current phase
- Number of satellites fixed to `5`
- HDOP fixed to `3`
- Geoid separation left blank for current phase
- Companion ZDA output at `1 Hz` on the same enabled GGA transport path
- ZDA output is always enabled with GGA and is not user-configurable in the UI

Implementation note:
- Strict checksum generation required.

### 4.1.1 NMEA ZDA (Time)
Must include:
- UTC time derived from PC time
- UTC day, month, and year
- Local zone hour/minute fields fixed to `00,00`

Behavior:
- Emit once per second for every enabled GGA stream.
- Use the same shared runtime time base that drives all protocol timestamps.

### 4.2 NMEA HDT (Heading)
Must include:
- True heading
- NMEA checksum

### 4.3 TSS1 (Motion)
Must include:
- Pitch
- Roll
- Heave

Canonical format string:
- `:aabbbb shhhhx srrrr spppp<CR><LF>`

Field definitions:
- `aa`: sway acceleration, 2-character hex, scale = `0.03835 m/s^2` per LSB.
- `bbbb`: heave acceleration, 4-character hex, scale = `0.000625 m/s^2` per LSB.
- `s` before `hhhh`: sign character for heave position.
   - Positive value: space (` `)
   - Negative value: minus (`-`)
- `hhhh`: heave position, 4-digit decimal in centimeters (positive is up).
- `x`: status character.
   - `U`: unaided/stable
   - `u`: unaided/unstable
   - `G`: speed aided/stable
   - `g`: speed aided/unstable
   - `H`: heading aided/stable
   - `h`: heading aided/unstable
   - `F`: full aided/stable
   - `f`: full aided/unstable
- `s` before `rrrr`: sign character for roll angle.
   - Positive value: space (` `)
   - Negative value: minus (`-`)
- `rrrr`: roll angle, 4-digit decimal, hundredths of a degree.
   - Sign convention for simulator output: positive roll = starboard down, port up.
- `s` before `pppp`: sign character for pitch angle.
   - Positive value: space (` `)
   - Negative value: minus (`-`)
- `pppp`: pitch angle, 4-digit decimal, hundredths of a degree.

Datagram behavior:
- ASCII fixed-length record.
- Starts with `:` and terminates with `<CR><LF>`.

Sample payload provided by user:
- `003D43 0000F-0082 0114`

v1 implementation defaults for simulator output:
- `x` status defaults to `F` unless user config overrides.
- Positive values must use a leading space sign character.

### 4.4 S7K (Sonar)
v1 user controls:
- Number of soundings: selectable only from {256, 512, 1024}
- Swath angle
- Nadir depth

v1 beam synthesis requirement:
- Compute beam geometry from selected beam count, swath angle, and nadir depth, then derive per-beam outputs.

Output order:
- Follow standard S7K output ordering for emitted records.

Timing behavior:
- S7K time tags derive from the same shared UTC time base as ZDA.
- The one-second ZDA boundary acts as the anchor time.
- S7K records between ZDA emissions use interpolated timestamps from that anchor.

## 5. Networking Model (Confirmed + Proposed)

Transports per output stream:
- UDP publisher endpoint (host:port)
- TCP server endpoint (bind IP + port)
- Multicast group + port + interface

TCP behavior (confirmed direction):
- Simulator acts as server.

Proposed TCP details:
- Multiple client connections allowed per stream
- Stream starts regardless of client connection state
- Option for late clients to receive current packets only (no backlog)

## 6. UI Plan (Desktop)

Primary screens/panels:
- Device list panel (each device has own settings)
- Stream config panel:
  - Enable/disable GGA/HDT/TSS1/S7K
  - Assign protocol and port per stream
  - Packet rate display and validation
- Motion/position panel:
  - Start lat/lon/height
  - Speed and heading
  - Oscillation settings
- Sonar panel:
  - Soundings (256/512/1024)
  - Swath angle
  - Nadir depth
- Runtime panel:
  - Start/stop
  - Per-stream packet counters
  - Connection status for TCP clients
   - Per-stream transport status text
  - Error log

Profile management:
- Save profile to JSON
- Load profile from JSON
- Validate and migrate schema version on load
- Persist per-device sonar and stream settings

## 7. Software Architecture (Recommended)

Layers:
1. Core Simulation Engine
   - Deterministic state update loop
   - Great-circle propagation
   - Motion generator
2. Message Encoders
   - GGA encoder
   - HDT encoder
   - TSS1 encoder
   - S7K encoder
3. Transport Publishers
   - UDP sender
   - TCP server broadcaster
   - Multicast sender
4. Application/UI Layer
   - View models and validation
   - Device/stream orchestration
   - Profile persistence

Key interfaces (example):
- ISimStateProvider
- IMessageEncoder<TState>
- IStreamPublisher
- IDeviceRuntime

## 8. Acceptance Targets for v1

- Can configure >= 2 devices with independent settings.
- Can emit GGA/HDT/TSS1 at 50 Hz and S7K at 12 Hz concurrently.
- Can select sonar beam count from 256/512/1024 only.
- Emits GGA with fixed values: quality=4, satellites=5, HDOP=3, geoid separation blank.
- TCP server accepts client connections and transmits selected stream continuously.
- Output byte streams validate against checksum/format rules for GGA/HDT/TSS1.
- S7K record order follows selected standard ordering.

## 9. Remaining Decisions Needed Before Coding

1. Confirm exact S7K record set IDs and record ordering expected by your downstream parser.
2. Confirm whether S7K and NMEA streams should carry synchronized timestamps from one clock source.
3. Confirm preferred desktop framework:
   - .NET 8 + Avalonia (cross-platform path)
   - .NET 8 + WPF (Windows-optimized)

## 10. Proposed Next Build Step

Implement Phase 1 foundation:
- Project scaffold
- UI shell with device/stream configuration
- Simulation clock + great-circle propagation
- GGA/HDT encoders
- UDP/TCP/multicast transport skeleton
- Runtime monitor panel

Then Phase 2:
- TSS1 encoder finalization
- S7K first record set and ordering
- Sonar beam synthesis logic
