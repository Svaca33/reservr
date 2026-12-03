// Each test collection starts its own app. Two apps starting at once build the API
// concurrently and fail, so collections in this project never run in parallel.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
