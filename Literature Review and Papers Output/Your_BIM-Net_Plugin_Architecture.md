# HOW TO USE BIM-Net++ IN YOUR REVIT PLUGIN
## Complete Practical Implementation Guide

---

## THE CORE IDEA: 4-Step Pipeline

Your application workflow is:

```
1. User loads point cloud
           ↓
2. BIM-Net++ runs segmentation
   (assigns label to each point)
           ↓
3. Post-processing
   (group points by label, extract geometry)
           ↓
4. Generate Revit objects
   (walls, doors, floors, etc.)
```

This is **opposite** to what the paper used them for. They had the BIM model first. You're generating it from scratch.

---

## STEP 1: Load Point Cloud into Your Application

**What you need:**
- .xyz or .las/.laz point cloud files
- Parse them into arrays of coordinates: `[(x1, y1, z1), (x2, y2, z2), ...]`

**In Antigravity IDE + Revit MCP context:**
- Read segmented `.xyz` files (you mentioned these)
- Pre-process: normalize coordinates, downsample if necessary (10.2M points is a lot)

---

## STEP 2: Run BIM-Net++ Segmentation

This is where the paper's model enters your workflow.

### 2a. What BIM-Net++ Does

```
Input: Point cloud (your raw scan)
    ↓
Neural network processes it
    ↓
Output: For each point → predicted label
    ["wall", "floor", "door", "window", "beam", "column", "stair", "roof"]
    + confidence score (0-1)
```

**Key insight:** BIM-Net++ doesn't care that you don't have a BIM model yet. It just looks at geometry + positioning and says "this looks like a wall shape," "that looks like a door."

### 2b. How to Integrate BIM-Net++

**Option A: Use Pre-trained Weights (Easiest)**
*Reference:* "Fully Automated Scan-to-BIM Via Point Cloud Instance Segmentation," 2023 IEEE International Conference on Image Processing (ICIP), DOI: [10.1109/ICIP49359.2023.10222064](https://doi.org/10.1109/ICIP49359.2023.10222064)

The paper released code on GitHub: https://github.com/LTTM/Scan-to-BIM

You can:
1. Clone the repository
2. Download their trained weights (pretrained on HePIC dataset)
3. Load the model in your Python backend
4. Run inference on your point cloud

**Code skeleton:**
```python
import torch
from model import BIMNet_pp  # from their repo

# Load pre-trained weights
model = BIMNet_pp()
model.load_state_dict(torch.load("bim_net_plus_plus_weights.pth"))
model.eval()

# Your point cloud (voxelized, 96×96×96 blocks as they used)
point_cloud_tensor = voxelize(your_point_cloud)

# Run segmentation
with torch.no_grad():
    predictions = model(point_cloud_tensor)
    
# predictions shape: [N, 8] where 8 = number of classes
# Each row = probabilities for [wall, floor, roof, door, window, beam, column, stair]
```

**Option B: Fine-tune on Your Own Data (Better for Your Specific Buildings)**
1. Collect a small labeled dataset from your target building
2. Use their pre-training approach (pre-train on S3DIS or HePIC, then fine-tune)
3. Train for a few epochs with your data
4. Use the custom weights

This would involve:
- Manually labeling ~10-20 rooms from your scans
- Running their training code with modified hyperparameters
- Saving new weights

### 2c. Voxelization (Important Detail)

BIM-Net++ expects **voxelized** input (3D grid), not raw point clouds.

```python
def voxelize(point_cloud, voxel_size=0.1, grid_size=96):
    """
    Convert raw point cloud to voxel grid.
    
    Input: [[x1, y1, z1], [x2, y2, z2], ...]
    Output: 3D boolean array (96, 96, 96)
    """
    # Normalize points to [0, grid_size)
    min_coords = point_cloud.min(axis=0)
    max_coords = point_cloud.max(axis=0)
    normalized = (point_cloud - min_coords) / (max_coords - min_coords) * grid_size
    
    # Create empty grid
    grid = np.zeros((grid_size, grid_size, grid_size), dtype=bool)
    
    # Mark occupied voxels
    for x, y, z in normalized.astype(int):
        if 0 <= x < grid_size and 0 <= y < grid_size and 0 <= z < grid_size:
            grid[x, y, z] = True
    
    return grid.astype(np.float32)
```

---

## STEP 3: Post-Processing (Instantiation & Geometry Extraction)

Once BIM-Net++ predicts labels, you have:
```
Point 1 → wall (confidence 0.92)
Point 2 → wall (confidence 0.88)
Point 3 → floor (confidence 0.95)
Point 4 → door (confidence 0.78)
...
```

Now you need to:
1. **Group points by label** (all wall points together, all door points together)
2. **Instantiate** (separate Wall1, Wall2, Wall3 based on proximity)
3. **Extract geometry** (find wall thickness, height, axis; find door centroid, etc.)

### 3a. Instantiation: RANSAC for Planar Elements (Walls, Floors, Roofs)

The paper used **RANSAC** to find individual planes.

```python
from sklearn.cluster import DBSCAN
import numpy as np

def extract_wall_instances(wall_points):
    """
    Input: All points labeled as 'wall'
    Output: List of walls, each with [centroid, normal, bounds]
    """
    walls = []
    remaining = wall_points.copy()
    
    while len(remaining) > 100:  # While we have enough points
        # Find one plane
        plane = ransac_fit_plane(remaining)
        
        # Get all points close to this plane
        inliers = points_close_to_plane(remaining, plane, threshold=0.05)
        
        if len(inliers) > 50:
            # Extract geometry
            wall_geo = extract_wall_geometry(inliers)
            walls.append(wall_geo)
        
        # Remove used points
        remaining = remaining[~inliers_mask]
    
    return walls

def ransac_fit_plane(points, iterations=100):
    """Simplified RANSAC to find one plane from points"""
    best_plane = None
    best_count = 0
    
    for _ in range(iterations):
        # Pick 3 random points
        idx = np.random.choice(len(points), 3, replace=False)
        p1, p2, p3 = points[idx]
        
        # Fit plane through these 3 points
        normal = np.cross(p2 - p1, p3 - p1)
        normal = normal / np.linalg.norm(normal)
        
        # Count inliers
        distances = np.abs(np.dot(points - p1, normal))
        inlier_count = np.sum(distances < 0.05)
        
        if inlier_count > best_count:
            best_plane = (p1, normal)
            best_count = inlier_count
    
    return best_plane
```

### 3b. Instantiation: DBSCAN for Non-Planar Elements (Doors, Windows, Stairs)

```python
from sklearn.cluster import DBSCAN

def extract_door_instances(door_points):
    """
    Input: All points labeled as 'door'
    Output: List of individual doors with [centroid, dimensions]
    """
    # Cluster spatially close points
    clustering = DBSCAN(eps=0.2, min_samples=5).fit(door_points)
    labels = clustering.labels_
    
    doors = []
    for cluster_id in set(labels):
        if cluster_id == -1:  # noise
            continue
        
        cluster_points = door_points[labels == cluster_id]
        
        # Extract door info
        centroid = cluster_points.mean(axis=0)
        bounds = {
            'min': cluster_points.min(axis=0),
            'max': cluster_points.max(axis=0)
        }
        
        doors.append({
            'centroid': centroid,
            'bounds': bounds,
            'point_count': len(cluster_points)
        })
    
    return doors
```

### 3c. Extract Geometric Properties

**For walls:**
```python
def extract_wall_geometry(wall_points):
    """
    Find: thickness, height, axis (centerline)
    """
    # Find two parallel planes (outer + inner surfaces)
    plane1 = ransac_fit_plane(wall_points)
    
    # Get points on opposite side
    far_points = wall_points[
        np.dot(wall_points - plane1[0], plane1[1]) > 0.1
    ]
    
    plane2 = ransac_fit_plane(far_points)
    
    # Thickness = distance between planes
    thickness = np.abs(
        np.dot(plane1[0] - plane2[0], plane1[1])
    )
    
    # Height = range in Z direction
    height = wall_points[:, 2].max() - wall_points[:, 2].min()
    
    # Centerline axis
    axis_start = (plane1[0] + plane2[0]) / 2
    axis_end = axis_start + plane1[1] * 1.0  # unit vector
    
    return {
        'thickness': thickness,
        'height': height,
        'axis_start': axis_start,
        'axis_end': axis_end,
        'normal': plane1[1]
    }
```

**For doors:**
```python
def extract_door_geometry(door_points):
    """Find door location, size, host wall"""
    centroid = door_points.mean(axis=0)
    
    # Bounding box size
    min_pt = door_points.min(axis=0)
    max_pt = door_points.max(axis=0)
    width = max_pt[0] - min_pt[0]
    height = max_pt[2] - min_pt[2]
    
    return {
        'centroid': centroid,
        'width': width,
        'height': height,
        'placement_point': centroid  # where to place door family
    }
```

---

## STEP 4: Generate Revit Objects

Use Dynamo (or Revit API via your MCP) to create actual BIM geometry.

### 4a. Create Wall

```python
# Pseudo-code (actual Dynamo/Revit API syntax differs)

for wall_geo in walls:
    # Create location line from axis
    line = Line(
        start=wall_geo['axis_start'],
        end=wall_geo['axis_end']
    )
    
    # Create wall
    wall = Wall.Create(
        level='Level 1',
        curve=line,
        wall_type='Generic - 200mm',  # adjust as needed
        is_structural=False
    )
    
    # Set properties
    wall.Width = wall_geo['thickness']
    wall.Height = wall_geo['height']
```

### 4b. Create Door

```python
for door_geo in doors:
    # Find host wall (closest wall to door)
    host_wall = find_closest_wall(door_geo['centroid'], walls)
    
    # Create door family instance
    door = FamilyInstance.Create(
        document=doc,
        location=door_geo['placement_point'],
        family_symbol='Single-Flush Doors - Single Glass',  # or load from library
        level=host_wall.Level,
        is_structural=False
    )
    
    # Host to wall
    door.HostFace = host_wall.GetClosestFace(door_geo['centroid'])
    door.Width = door_geo['width']
```

### 4c. Integrate with Antigravity IDE + Revit MCP

In your MCP server:
```python
# In your MCP tool handler

def scan_to_bim(point_cloud_path: str, building_type: str = "generic"):
    """
    Main entry point for your plugin.
    
    1. Load point cloud
    2. Run BIM-Net++ segmentation
    3. Extract instances
    4. Generate Revit objects
    """
    
    # Step 1
    points = load_xyz(point_cloud_path)
    
    # Step 2
    voxel_grid = voxelize(points)
    predictions = bim_net_pp_model(voxel_grid)
    labels = np.argmax(predictions, axis=-1)
    
    # Step 3
    walls = extract_wall_instances(points[labels == 0])
    doors = extract_door_instances(points[labels == 3])
    floors = extract_floor_instances(points[labels == 1])
    # ... etc
    
    # Step 4
    revit_walls = create_revit_walls(walls)
    revit_doors = create_revit_doors(doors)
    revit_floors = create_revit_floors(floors)
    
    return {
        'status': 'success',
        'elements_created': {
            'walls': len(revit_walls),
            'doors': len(revit_doors),
            'floors': len(revit_floors)
        }
    }
```

---

## PRACTICAL ARCHITECTURE FOR YOUR SYSTEM

```
┌─────────────────────────────────────────┐
│         Revit (User Interface)          │
│  (View the generated BIM model)         │
└──────────────────┬──────────────────────┘
                   │
                   ↓ Revit MCP API calls
┌─────────────────────────────────────────┐
│    MCP Server (Your Python Backend)     │
│                                         │
│  ┌─────────────────────────────────┐   │
│  │  scan_to_bim() handler          │   │
│  │  - Load point cloud             │   │
│  │  - Run BIM-Net++ segmentation   │   │
│  │  - Extract instances & geometry │   │
│  │  - Create Revit objects         │   │
│  └─────────────────────────────────┘   │
│                                         │
│  ┌─────────────────────────────────┐   │
│  │  BIM-Net++ Model                │   │
│  │  (PyTorch, pre-trained weights) │   │
│  └─────────────────────────────────┘   │
│                                         │
│  ┌─────────────────────────────────┐   │
│  │  Helper Functions               │   │
│  │  - voxelize()                   │   │
│  │  - RANSAC plane fitting         │   │
│  │  - DBSCAN clustering            │   │
│  │  - Geometry extraction          │   │
│  └─────────────────────────────────┘   │
└──────────────────┬──────────────────────┘
                   │
                   ↓ File I/O
         ┌─────────────────────┐
         │  .xyz Point Clouds  │
         │  (Your inputs)      │
         └─────────────────────┘
```

---

## HANDLING LIMITATIONS

### The Class Imbalance Problem

Doors and stairs are **rare** in point clouds. BIM-Net++ handles this with class re-weighting. You might see:
- Walls: 95% accuracy
- Doors: 60% accuracy  
- Stairs: 50% accuracy

**What to do:**
1. **Post-process predictions**: Filter low-confidence predictions
2. **Manual refinement**: Let users click to add/remove detected elements
3. **Feedback loop**: Collect corrections, fine-tune the model

```python
def filter_predictions(predictions, confidence_threshold=0.75):
    """Only keep high-confidence predictions"""
    labels = np.argmax(predictions, axis=-1)
    confidences = np.max(predictions, axis=-1)
    
    # Zero out low-confidence predictions
    labels[confidences < confidence_threshold] = -1  # Unknown
    
    return labels
```

### Memory & Performance

HePIC dataset is 8.9M points. Your scans might be larger.

**Optimization:**
1. Process room-by-room (the paper split into 91 rooms)
2. Downsample if necessary (voxel grid already does this)
3. Run on GPU if available (BIM-Net++ is 5x faster on GPU)

```python
def process_large_scan(point_cloud_path, room_size_voxels=96):
    """
    Split large scan into room-sized chunks,
    process each separately.
    """
    points = load_xyz(point_cloud_path)
    
    # Spatial grid
    grid = create_spatial_grid(points, cell_size=10.0)  # 10m cells
    
    all_elements = []
    
    for cell_points in grid:
        voxelized = voxelize(cell_points, grid_size=96)
        predictions = bim_net_pp_model(voxelized)
        
        # Extract objects from this cell
        elements = extract_instances(cell_points, predictions)
        all_elements.extend(elements)
    
    return all_elements
```

---

## HOW DOES THIS COMPARE TO THE PAPER?

| Aspect | Paper's Use | Your Application |
|--------|-------------|------------------|
| **Input** | Point cloud (from scan) | Point cloud (from scan) ✅ |
| **BIM Model** | Already had manual BIM | YOU'RE BUILDING IT ✅ |
| **BIM-Net++ role** | Validation layer | **THE CORE** - semantic segmentation |
| **Automatic labels** | From comparing scan to existing BIM | From predicting labels directly ✅ |
| **Geometry extraction** | RANSAC, DBSCAN, etc. | RANSAC, DBSCAN, etc. ✅ |
| **BIM generation** | Dynamo visual programming | Dynamo visual programming ✅ |

**Bottom line:** You're using the exact same pipeline, but skipping their "comparison to existing BIM" step. BIM-Net++ becomes the star of your workflow, not a supporting player.

---

## NEXT STEPS FOR YOUR PROJECT

1. **Clone the repo**: https://github.com/LTTM/Scan-to-BIM
2. **Test on a small scan**: Run BIM-Net++ on your point cloud, see the output
3. **Implement post-processing**: RANSAC, DBSCAN, geometry extraction
4. **Build the MCP plugin**: Wire it up to Revit
5. **Iterate**: Collect user feedback, fine-tune the model on your buildings

You now have a complete blueprint. The hard part is done by the paper—you're just orchestrating the pieces into an application.