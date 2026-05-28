"""
BIM-Net 3D CNN architecture from the Scan-to-BIM reference implementation.

Source: https://github.com/LTTM/Scan-to-BIM (model/bimnet.py), used under the
repository's licence. We vendor a minimal copy so the sidecar can load
``bim_net_plus_plus_weights.pth`` without depending on an external checkout.
"""

from __future__ import annotations

from dataclasses import dataclass

from torch import nn
from torch.nn import functional as F


class SepConv(nn.Module):
    def __init__(
        self,
        inchs: int,
        outchs: int,
        kernel: int,
        dilation: int = 1,
        project: bool = True,
    ) -> None:
        super().__init__()
        self.project = project
        if project:
            self.proj = nn.Conv3d(inchs, outchs, 1, bias=False)
            self.pbn = nn.BatchNorm3d(outchs)

        self.cx = nn.Conv3d(
            outchs,
            outchs,
            (kernel, 1, 1),
            padding=(dilation * (kernel // 2), 0, 0),
            dilation=dilation,
            bias=False,
        )
        self.cy = nn.Conv3d(
            outchs,
            outchs,
            (1, kernel, 1),
            padding=(0, dilation * (kernel // 2), 0),
            dilation=dilation,
            bias=False,
        )
        self.cz = nn.Conv3d(
            outchs,
            outchs,
            (1, 1, kernel),
            padding=(0, 0, dilation * (kernel // 2)),
            dilation=dilation,
            bias=False,
        )
        self.cbn = nn.BatchNorm3d(outchs)
        self.relu = nn.ReLU(inplace=True)

    def forward(self, x):
        if self.project:
            x = self.proj(x)
            x0 = self.pbn(x)
        else:
            x0 = x

        x = self.cx(x)
        x = self.cy(x)
        x = self.cz(x)
        x = self.cbn(x) + x0
        x = self.relu(x)
        return x


class SepInvRes(nn.Module):
    def __init__(self, inchs: int, midchs: int) -> None:
        super().__init__()
        self.conv0 = nn.Conv3d(inchs, midchs, 1, bias=False)
        self.bn0 = nn.InstanceNorm3d(midchs)
        self.conv1 = SepConv(midchs, midchs, 7, project=False)
        self.bn1 = nn.InstanceNorm3d(midchs)
        self.conv2 = nn.Conv3d(midchs, inchs, 1, bias=False)

    def forward(self, x0):
        x = self.conv0(x0)
        x = self.bn0(x)
        x = self.conv1(x)
        x = self.bn1(x)
        x = self.conv2(x) + x0
        return x


@dataclass(frozen=True)
class BIMNetLayout:
    conv0_out: int = 16
    rn1_mid: int = 64
    conv1_out: int = 8
    rn2_mid: int = 48
    conv2_out: int = 32
    rn3_mid: int = 96
    conv3_out: int = 16
    rn4_mid: int = 64
    conv4_out: int = 128


def _state_out_channels(state: dict[str, nn.Parameter], key: str) -> int:
    tensor = state.get(key)
    if tensor is None:
        raise ValueError(f"Checkpoint is missing required tensor '{key}'.")
    return int(tensor.shape[0])


def infer_layout_from_state(state: dict[str, nn.Parameter]) -> BIMNetLayout:
    """Infer intermediate channel widths from a checkpoint state_dict."""
    return BIMNetLayout(
        conv0_out=_state_out_channels(state, "conv0.proj.weight"),
        rn1_mid=_state_out_channels(state, "rn1.conv0.weight"),
        conv1_out=_state_out_channels(state, "conv1.proj.weight"),
        rn2_mid=_state_out_channels(state, "rn2.conv0.weight"),
        conv2_out=_state_out_channels(state, "conv2.proj.weight"),
        rn3_mid=_state_out_channels(state, "rn3.conv0.weight"),
        conv3_out=_state_out_channels(state, "conv3.proj.weight"),
        rn4_mid=_state_out_channels(state, "rn4.conv0.weight"),
        conv4_out=_state_out_channels(state, "conv4.proj.weight"),
    )


class BIMNet(nn.Module):
    """Voxel BIM-Net / BIM-Net++ style 3D CNN (binary occupancy in, class logits out)."""

    def __init__(self, num_classes: int = 8, layout: BIMNetLayout | None = None) -> None:
        super().__init__()
        layout = layout or BIMNetLayout()

        self.conv0 = SepConv(1, layout.conv0_out, 7)
        self.pool = nn.MaxPool3d(3, 2, padding=1)

        self.rn1 = SepInvRes(layout.conv0_out, layout.rn1_mid)
        self.bn1 = nn.InstanceNorm3d(layout.conv0_out)
        self.conv1 = SepConv(layout.conv0_out, layout.conv1_out, 7)

        self.rn2 = SepInvRes(layout.conv1_out, layout.rn2_mid)
        self.bn2 = nn.InstanceNorm3d(layout.conv1_out)
        self.conv2 = SepConv(layout.conv1_out, layout.conv2_out, 7)

        self.rn3 = SepInvRes(layout.conv2_out, layout.rn3_mid)
        self.bn3 = nn.InstanceNorm3d(layout.conv2_out)
        self.conv3 = SepConv(layout.conv2_out, layout.conv3_out, 7)

        self.rn4 = SepInvRes(layout.conv3_out, layout.rn4_mid)
        self.bn4 = nn.InstanceNorm3d(layout.conv3_out)
        self.conv4 = SepConv(layout.conv3_out, layout.conv4_out, 7)

        self.out = SepConv(layout.conv4_out, num_classes, 3)
        self.relu = nn.ReLU()

    def forward(self, x):
        x = self.conv0(x)
        x = self.pool(x)
        x = self.relu(x)

        x = self.rn1(x)
        x = self.bn1(x)
        x = self.conv1(x)
        x = self.pool(x)
        x = self.relu(x)

        x = self.rn2(x)
        x = self.bn2(x)
        x = self.conv2(x)
        x = self.relu(x)

        x = self.rn3(x)
        x = self.bn3(x)
        x = self.conv3(x)
        x = self.relu(x)

        x = self.rn4(x)
        x = self.bn4(x)
        x = self.conv4(x)
        x = self.relu(x)

        x = self.out(x)
        x = F.interpolate(x, scale_factor=4, mode="trilinear", align_corners=True)
        return x
