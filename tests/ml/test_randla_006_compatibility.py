from pathlib import Path


WORKER = Path("ml/randla_worker.py")
MULTIBLOCK = Path("ml/randla_multiblock_room_infer.py")


def test_worker_uses_006_custom_multiblock_bridge():
    source = WORKER.read_text(encoding="utf-8")

    assert "ml.randla_multiblock_room_infer" in source
    assert "worker_multiblock_phase4_outputs.npz" in source
    assert "worker_scene_prediction.json" in source
    assert "--query-order" in source
    assert '"distance"' in source
    assert "ml.randla_official_s3dis_observe" not in source
    assert "worker_official_s3dis_scene_prediction.json" not in source


def test_multiblock_default_query_order_matches_006_distance_order():
    source = MULTIBLOCK.read_text(encoding="utf-8")

    assert 'DEFAULT_QUERY_ORDER = "distance"' in source
    assert 'choices=("distance", "shuffled")' in source
    assert 'matches_006_multiblock_order' in source
