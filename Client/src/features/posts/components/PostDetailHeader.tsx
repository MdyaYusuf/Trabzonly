import { useState } from 'react'
import { Link } from 'react-router-dom'
import { toast } from 'react-toastify'
import { useAppSelector } from '../../../core/store/hooks'
import { toSafeImageUrl } from '@/core/utils/safeImageUrl'
import { UserProfileLink } from '../../users/components/UserProfileLink'
import userService from '../../users/userService'
import type { PostResponseDto } from '../postTypes'
import { estimateReadTimeLabel } from '../utils/estimateReadTime'

type PostDetailHeaderProps = {
  post: PostResponseDto
  textScale: number
  onTextScaleChange: (value: number) => void
}

function formatPublishedLabel(isoDate: string): string {
  return new Date(isoDate).toLocaleDateString('tr-TR', {
    day: 'numeric',
    month: 'long',
    year: 'numeric',
  })
}

function initialsFromUsername(username: string): string {
  const cleaned = username.trim()

  if (cleaned.length === 0) {
    return '?'
  }

  return cleaned.slice(0, 2).toUpperCase()
}

export function PostDetailHeader({
  post,
  textScale,
  onTextScaleChange,
}: PostDetailHeaderProps) {
  const isAuthenticated = useAppSelector((state) => state.auth.isAuthenticated)
  const currentUser = useAppSelector((state) => state.auth.user)
  const currentUserId = currentUser?.id
  const [isFollowing, setIsFollowing] = useState(post.isAuthorFollowedByCurrentUser ?? false)
  const [isFollowUpdating, setIsFollowUpdating] = useState(false)
  const readTimeLabel = estimateReadTimeLabel(post.description, post.content)
  const safeAuthorProfileImageUrl = toSafeImageUrl(post.authorProfileImageUrl)
  const canFollow =
    isAuthenticated && currentUserId != null && currentUserId !== post.userId
  const canEdit =
    isAuthenticated &&
    currentUserId != null &&
    (currentUserId === post.userId || currentUser?.roleName === 'Admin')

  async function handleFollowToggle() {
    if (!canFollow || isFollowUpdating) {
      return
    }

    setIsFollowUpdating(true)

    try {
      const result = isFollowing
        ? await userService.unfollow(post.userId)
        : await userService.follow(post.userId)

      if (result.success && result.data) {
        setIsFollowing(result.data.isFollowedByCurrentUser)
      }
    } catch {
      // apiClient already surfaces errors via toast
    } finally {
      setIsFollowUpdating(false)
    }
  }

  async function handleShare() {
    try {
      await navigator.clipboard.writeText(window.location.href)
      toast.success('Bağlantı panoya kopyalandı.')
    } catch {
      toast.error('Bağlantı kopyalanamadı.')
    }
  }

  return (
    <header className="mb-space-lg flex flex-col gap-space-md">
      <div className="flex flex-wrap items-center gap-space-sm">
        <span className="bg-primary-container px-space-sm py-space-xs font-kicker text-kicker font-bold text-on-primary uppercase">
          {post.categoryName}
        </span>
        <span className="font-body text-body-sm text-on-surface-variant">
          {formatPublishedLabel(post.createdDate)}
        </span>
        {readTimeLabel ? (
          <span className="font-body text-body-sm text-on-surface-variant">{readTimeLabel}</span>
        ) : null}
      </div>

      <h1 className="font-headline max-w-full text-headline-md leading-tight font-extrabold tracking-tight text-primary uppercase sm:text-[32px] sm:leading-9">
        {post.title}
      </h1>

      {post.description ? (
        <p
          className="font-body max-w-3xl leading-relaxed text-on-surface-variant"
          style={{ fontSize: `${textScale}rem` }}
        >
          {post.description}
        </p>
      ) : null}

      <div className="flex flex-wrap items-center justify-between gap-space-sm border-y border-surface-container py-space-sm">
        <div className="flex flex-wrap items-center gap-space-sm">
          <UserProfileLink
            username={post.authorUsername}
            aria-label={`@${post.authorUsername} profili`}
            className="font-headline flex h-10 w-10 shrink-0 items-center justify-center overflow-hidden rounded-full bg-primary-container text-[12px] font-bold text-on-primary"
          >
            {safeAuthorProfileImageUrl ? (
              <img
                src={safeAuthorProfileImageUrl}
                alt=""
                className="h-full w-full object-cover"
              />
            ) : (
              initialsFromUsername(post.authorUsername)
            )}
          </UserProfileLink>
          <div className="flex flex-wrap items-center gap-space-sm">
            <UserProfileLink
              username={post.authorUsername}
              className="font-label text-label-md font-bold text-on-surface transition-colors hover:text-primary"
            />
            {post.authorDisplayTag ? (
              <span className="bg-secondary px-1.5 py-0.5 font-kicker text-[9px] font-bold text-on-secondary uppercase">
                {post.authorDisplayTag}
              </span>
            ) : null}
            {canFollow ? (
              <button
                type="button"
                disabled={isFollowUpdating}
                onClick={() => {
                  void handleFollowToggle()
                }}
                className="font-kicker cursor-pointer px-space-xs py-0.5 text-kicker font-bold text-secondary uppercase disabled:cursor-not-allowed disabled:opacity-50"
              >
                {isFollowing ? 'Takiptesin' : 'Takip Et'}
              </button>
            ) : null}
          </div>
        </div>

        <div className="flex items-center gap-space-xs">
          {canEdit ? (
            <Link
              to={`/gonderiler/${post.id}/duzenle`}
              className="bg-surface-container px-space-sm py-1 font-label text-label-md font-bold text-primary uppercase"
            >
              Düzenle
            </Link>
          ) : null}
          <button
            type="button"
            onClick={() => {
              onTextScaleChange(Math.max(0.9, textScale - 0.1))
            }}
            className="cursor-pointer bg-surface-container px-space-sm py-1 font-label text-label-md"
            title="Yazı boyutunu küçült"
            aria-label="Yazı boyutunu küçült"
          >
            A-
          </button>
          <button
            type="button"
            onClick={() => {
              onTextScaleChange(Math.min(1.3, textScale + 0.1))
            }}
            className="cursor-pointer bg-surface-container px-space-sm py-1 font-label text-label-md"
            title="Yazı boyutunu büyüt"
            aria-label="Yazı boyutunu büyüt"
          >
            A+
          </button>
          <button
            type="button"
            onClick={() => {
              void handleShare()
            }}
            className="cursor-pointer bg-surface-container p-space-xs text-on-surface"
            title="Paylaş"
            aria-label="Paylaş"
          >
            <span className="material-symbols-outlined text-base">share</span>
          </button>
        </div>
      </div>
    </header>
  )
}
