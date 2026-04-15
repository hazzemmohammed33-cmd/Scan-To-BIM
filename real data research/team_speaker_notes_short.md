# PCO Research Speaker Notes

## Opening Summary

The main result of the research is that the project is in a good position on the structural side, but HVAC work needs more data and a smarter recognition stage.

Right now, the pipeline is strong for structure-first processing. The next step is to keep that progress moving while preparing the pipeline for HVAC recognition through machine learning.

## Structural Datasets

We currently have three main structural-element datasets in focus: **Craslab**, **S3DIS**, and **InLUT3D**.

**Craslab** is the strongest immediate structural test dataset. It is useful because it is indoor, labeled, and closely aligned with Scan-to-BIM work. It also comes in a practical labeled text format, so it fits the current workflow well.

**S3DIS** is now downloaded and ready to support structural testing. It matters because it includes common indoor building classes like walls, floors, ceilings, beams, columns, doors, and windows. Its format is also compatible with the type of preprocessing and conversion we already expect in the pipeline.

**InLUT3D** is still to be downloaded because of its large size. Even so, it remains valuable because it adds another indoor labeled source for structural evaluation. Its format is workable for the pipeline, so it is more of a download and preparation task than a research risk.

Overall, these datasets matter because they give us labeled indoor scenes, structural classes, and usable formats. That makes them practical for testing and improving the current structural pipeline without needing a major workflow reset.

## HVAC Dataset Status

For HVAC, the data situation is more limited.

Some HVAC data is available now, and some important datasets still need direct author contact. Based on the current research notes, the ready-to-download HVAC-related datasets are **PSNet5**, **UGD**, and **Pipework**. At the same time, we still need to contact the authors of three HVAC-related research papers to request access to additional data, with **CLOI** and **Purdue Open-Ceiling MEP** being the clearest confirmed examples in the notes.

So the practical message is simple: we can start HVAC experiments now, but some of the stronger datasets are still behind direct access requests.

## Pipeline Modifications Needed

The pipeline needs to grow in a few clear ways.

First, it needs better **format handling**. Structural and HVAC datasets do not all come in the same file format, so the pipeline should read compatible text-based inputs now and stay open to added converters where needed.

Second, it needs stronger **data preparation**. That includes cleaner preprocessing, consistent label handling, and preparation steps that make later segmentation and classification more reliable.

Third, we need better **segmentation and classification** logic. Rule-based geometry works well for large planar structure like walls, floors, and ceilings, but it becomes weak for ducts, pipes, fittings, and other varied HVAC shapes.

So the pipeline cannot stay purely rule-based if we want better HVAC recognition. It is now evolving from structural detection into a broader recognition pipeline that can support machine learning when geometry rules are no longer enough.

## Relevance of the ML Video

The shared machine learning video is relevant as background for the project because it helps explain the shift from handcrafted geometric logic to learned recognition.

In simple terms, it supports the idea that once the shapes become more varied and less predictable, the system has to learn patterns from data instead of depending only on fixed rules. That makes it a useful background reference for the ML side of the pipeline.

I could not fully verify the exact Facebook video contents from the current workspace, so this point is written carefully as a high-level relevance note rather than a detailed content summary.

## HVAC Deep Learning Phase

The HVAC Deep Learning phase is the more advanced part of the roadmap.

Its role is to move from coarse recognition toward stronger semantic understanding of HVAC elements. This phase depends mainly on having enough training data and choosing the right model.

It is important, but it is not the deepest current focus yet. Right now, the more practical priority is to keep structural work moving, organize the available HVAC data, and prepare the pipeline so deeper model training can happen on a stronger base.

## Closing Summary

In short, the structural side is in a usable position now because we already have strong datasets and a practical testing path.

For HVAC, we can begin with the data already available, request access to the harder-to-get datasets, and keep updating the pipeline so it can move from rule-based structure detection toward ML-based recognition in a controlled way.
