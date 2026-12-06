# Reviewed4.20page validator shared by profile generation and recommended launch.
$reference=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'page-validation-reference-420.json') -Raw|ConvertFrom-Json -AsHashtable
function Assert-Page($page,[string]$name){
 if($page.runes.Count-ne30){throw "$name requires30 rune slots."}
 foreach($slot in 1..30){
  $id=[string]$page.runes[[string]$slot];$r=$reference.runes[$id]
  $color=if($slot-le9){'red'}elseif($slot-le18){'yellow'}elseif($slot-le27){'blue'}else{'black'}
  if(-not$r-or$r.rune.type-ne$color-or$r.rune.tier-ne'3'){throw "$name invalid rune $id at slot $slot. Use the reviewed reference IDs."}
 }
 $total=0
 foreach($id in $page.talents.Keys){
  $rank=$page.talents[$id];$node=$reference.masteries[[string]$id]
  if(-not$node-or$rank-isnot[long]-and$rank-isnot[int]-or$rank-lt1-or$rank-gt$node.maxRank){throw "$name invalid mastery $id rank $rank."}
  $total+=$rank
  $below=0
  foreach($other in $page.talents.Keys){$o=$reference.masteries[[string]$other];if($o-and$o.tree-eq$node.tree-and$o.tier-lt$node.tier){$below+=$page.talents[$other]}}
  if($below-lt4*$node.tier){throw "$name lacks lower tier points for $id."}
  if($node.prerequisite-ne'0'-and$page.talents[$node.prerequisite]-ne$reference.masteries[$node.prerequisite].maxRank){throw "$name lacks full prerequisite for $id."}
 }
 if($total-ne30){throw "$name requires exactly30 mastery points, got $total."}
}
