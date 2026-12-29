# EuroCity prefab placement

Find assets by `placement` and `subCategory` in [the catalog](eurocity_asset_catalog.json). Place the prefab at `prefabPath` to retain its material and colliders. Measurements are in meters relative to the prefab root. Rotate local bounds and directions with the prefab.

- **Buildings** — Use `partyWallWidth` for adjoining walls and `mainDepth` for block depth. Face `streetFacades` toward the street and align `facadePlaneZ` with the frontage. Keep the local X intervals in `doorClearZonesX` open for access.
- **Props** — Apply `defaultYOffset` for mounting height and `snapStrideXZ` for repeated pieces. Check `notes` for exceptions, then verify clearance against colliders.
