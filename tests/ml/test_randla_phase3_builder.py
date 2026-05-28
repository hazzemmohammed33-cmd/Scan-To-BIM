import numpy as np

from ml.randla_phase3_builder import _deterministic_shuffle_indices
from ml.randla_phase3_builder import _deterministic_subsample_indices


def test_deterministic_shuffle_is_stable_and_changes_distance_sorted_order():
    indices = np.arange(64, dtype=np.int64)

    first = _deterministic_shuffle_indices(indices, seed=1234)
    second = _deterministic_shuffle_indices(indices, seed=1234)

    assert np.array_equal(first, second)
    assert sorted(first.tolist()) == indices.tolist()
    assert not np.array_equal(first, indices)


def test_deterministic_shuffle_prevents_center_biased_first_subsample():
    indices = np.arange(64, dtype=np.int64)
    shuffled = _deterministic_shuffle_indices(indices, seed=42)
    subsample = _deterministic_subsample_indices(shuffled.shape[0], shuffled.shape[0] // 4)

    selected = shuffled[subsample]

    assert np.max(selected) > 32
    assert np.min(selected) < 16
