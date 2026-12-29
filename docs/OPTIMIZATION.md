# Optimization and simplification

Runtime work is prepared outside report processing. Readability changes remove repeated work and state while retaining measured-data rules; shorter names or compressed formatting are not goals.

## Retained decisions

- `NodeMesh` caches triangle bounds, edge vectors, inverse areas, and boundary arithmetic. Bounds skip irrelevant triangles; robust predicates still decide inclusion. Correction allocates no managed memory in the existing checks.
- `CaptureBurst` sorts a fresh copy for each median and percentile. This allocates about 14 KB once per finished burst, which is not worth a reusable buffer. Every original report contributes.
- `CaptureDraft` keeps one contiguous recapture range and counts captured samples on demand. Completed nodes are validated once; export groups already-checked samples without rebuilding meshes.
- Acceptance serializes a snapshot once, so repeated Copy does not rebuild JSON or meshes.
- WPF uses automatic card heights, viewport-driven sizing, and cached guidance hit-test geometry.
- Incremental filter packaging tracks assemblies, symbols, metadata, notices, and scripts. Unchanged builds reuse the ZIP.
- Tablet matching uses Newtonsoft's structural JSON comparison instead of maintaining a manual mirror of OTD fields. The expected tree is prepared once; dictionary order is ignored and list order retained. This costs acquisition allocations but reduces maintenance; drawing correction is unaffected.

## Recorded measurements

The synthetic runner warms operations and reports the median of five passes plus managed bytes per operation. These are ranges over three runs on 2026-12-28, in Release with SDK 10.0.405 and .NET 10 on this Windows host.

| Operation | Time | Allocation |
| --- | ---: | ---: |
| Tablet-reference comparison | 34 µs | 22,864 bytes |
| Captured-count read, 10,000 slots | 4.3 µs | 0 bytes |
| Correction inside tilt hull | 0.17–0.33 µs | 0 bytes |
| Correction outside tilt hull | 0.19–0.20 µs | 0 bytes |
| Capture burst, 64 reports | 37 µs | 14,720 bytes |

These are local microbenchmarks, not hardware accuracy or latency claims. At 200 references/second, the comparison costs about 7 ms and 4.6 MB per second, excluding RPC reconstruction.

```powershell
dotnet run --project scripts/PerformanceChecks -c Release
```

The runner uses synthetic data and opens no daemon connection.
