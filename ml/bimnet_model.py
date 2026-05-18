"""
BIM-Net 3D CNN architecture from the Scan-to-BIM reference implementation.

Source: https://github.com/LTTM/Scan-to-BIM (model/bimnet.py), used under the
repository's licence. We vendor a minimal copy so the sidecar can load
``bim_net_plus_plus_weights.pth`` without depending on an external checkout.
"""

from __future__ import annotations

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


class BIMNet(nn.Module):
    """Voxel BIM-Net / BIM-Net++ style 3D CNN (binary occupancy in, class logits out)."""

    def __init__(self, num_classes: int = 8, channel_variant: str = "default") -> None:
        super().__init__()
        if channel_variant == "s3dis":
            conv2_out = 16
            conv3_out = 32
        else:
            conv2_out = 32
            conv3_out = 16

        self.conv0 = SepConv(1, 16, 7)
        self.pool = nn.MaxPool3d(3, 2, padding=1)

        self.rn1 = SepInvRes(16, 64)
        self.bn1 = nn.InstanceNorm3d(16)
        self.conv1 = SepConv(16, 8, 7)

        self.rn2 = SepInvRes(8, 48)
        self.bn2 = nn.InstanceNorm3d(8)
        self.conv2 = SepConv(8, conv2_out, 7)

        self.rn3 = SepInvRes(conv2_out, 96)
        self.bn3 = nn.InstanceNorm3d(conv2_out)
        self.conv3 = SepConv(conv2_out, conv3_out, 7)

        self.rn4 = SepInvRes(conv3_out, 64)
        self.bn4 = nn.InstanceNorm3d(conv3_out)
        self.conv4 = SepConv(conv3_out, 128, 7)

        self.out = SepConv(128, num_classes, 3)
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
