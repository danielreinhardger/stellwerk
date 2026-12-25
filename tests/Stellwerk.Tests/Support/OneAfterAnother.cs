// Several tests look at what runs on this PC, and some start programs of their own. Side by side they would see each other.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
