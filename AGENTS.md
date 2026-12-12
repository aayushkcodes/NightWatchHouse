# Agent instructions

Read the revised SRS and architecture in `docs/` before implementing a task.

- Developer A owns `Bootstrap/`, `Network/`, Unity project settings, packages and CI. A maintains `Contracts/` and `Fixtures/` with B and C.
- Developer B owns `Simulation/` and `Content/Tuning/`.
- Developer C owns `World/`, `Presentation/`, `Content/Maps/` and playtest documentation.
- Each developer owns the tests for their track. Coordinate changes to common contracts with affected owners and update the shared fixtures.
- Keep Unity-generated `.meta` files with their assets. Use the test commands and engine pins recorded by the team once the prototype passes.
